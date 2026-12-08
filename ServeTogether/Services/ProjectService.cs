using Microsoft.EntityFrameworkCore;
using ServeTogether.Data;
using ServeTogether.Models;

namespace ServeTogether.Services;

/// <summary>Outcome of a leader action, with a message the page can show as-is.</summary>
public record ServiceResult(bool Success, string Message, int? Id = null);

/// <summary>
/// Manages projects, time slots, helper limits, and volunteer rosters.
/// </summary>
public class ProjectService(ApplicationDbContext db, ILogger<ProjectService> logger)
{
    /// <summary>All projects, newest date first, with slots and sign-ups for counts.</summary>
    public async Task<List<ServiceProject>> GetAllAsync()
    {
        return await db.ServiceProjects
            .AsNoTracking()
            .Include(p => p.Slots)
                .ThenInclude(s => s.SignUps)
            .OrderByDescending(p => p.Date)
            .ToListAsync();
    }

    /// <summary>One project with its slots, or null if it doesn't exist.</summary>
    public async Task<ServiceProject?> GetAsync(int id)
    {
        return await db.ServiceProjects
            .AsNoTracking()
            .Include(p => p.Slots)
                .ThenInclude(s => s.SignUps)
            .FirstOrDefaultAsync(p => p.Id == id);
    }

    /// <summary>One project with every slot's volunteers.</summary>
    public async Task<ServiceProject?> GetRosterAsync(int id)
    {
        return await db.ServiceProjects
            .AsNoTracking()
            .Include(p => p.Slots)
                .ThenInclude(s => s.SignUps)
                    .ThenInclude(su => su.User)
            .FirstOrDefaultAsync(p => p.Id == id);
    }

    public async Task<ServiceResult> CreateAsync(ProjectForm form, string leaderId)
    {
        if (string.IsNullOrWhiteSpace(leaderId))
            return new(false, "You must be logged in as a leader to create a project.");

        if (form.Date is null)
            return new(false, "Please pick a date.");

        if (form.Date.Value.Date < DateTime.Today)
            return new(false, "A new project can't be scheduled in the past.");

        var project = new ServiceProject
        {
            Title = form.Title.Trim(),
            Description = string.IsNullOrWhiteSpace(form.Description)
                ? null : form.Description.Trim(),
            Location = form.Location.Trim(),
            Date = form.Date.Value.Date,
            CreatedById = leaderId
        };

        return await SaveAsync(
            () => db.ServiceProjects.Add(project),
            () => new ServiceResult(true,
                $"\"{project.Title}\" was created. Now add its time slots.",
                project.Id),
            "creating the project");
    }

    public async Task<ServiceResult> UpdateAsync(int id, ProjectForm form)
    {
        if (form.Date is null)
            return new(false, "Please pick a date.");

        var project = await db.ServiceProjects
            .Include(p => p.Slots)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (project is null)
            return new(false, "This project no longer exists. It may have been deleted.");

        var newDate = form.Date.Value.Date;

        // Move existing slots when the project date changes.
        var shift = newDate - project.Date.Date;

        if (shift != TimeSpan.Zero)
        {
            foreach (var slot in project.Slots)
            {
                slot.StartTime += shift;
                slot.EndTime += shift;
            }
        }

        project.Title = form.Title.Trim();
        project.Description = string.IsNullOrWhiteSpace(form.Description)
            ? null : form.Description.Trim();
        project.Location = form.Location.Trim();
        project.Date = newDate;

        return await SaveAsync(
            () => { },
            () => new ServiceResult(true, "Your changes were saved.", project.Id),
            "saving the project");
    }

    /// <summary>Deletes a project and its associated slots and sign-ups.</summary>
    public async Task<ServiceResult> DeleteAsync(int id)
    {
        var project = await db.ServiceProjects
            .FirstOrDefaultAsync(p => p.Id == id);

        if (project is null)
            return new(false, "This project was already deleted.");

        var title = project.Title;

        return await SaveAsync(
            () => db.ServiceProjects.Remove(project),
            () => new ServiceResult(true, $"\"{title}\" was deleted."),
            "deleting the project");
    }

    /// <summary>
    /// Creates a time slot with a valid helper capacity and time range.
    /// </summary>
    public async Task<ServiceResult> AddSlotAsync(int projectId, SlotForm form)
    {
        if (form.StartTime is null || form.EndTime is null)
            return new(false, "Please pick a start and end time.");

        if (form.EndTime <= form.StartTime)
            return new(false, "The end time must be after the start time.");

        if (form.Capacity is < 1 or > 200)
            return new(false, "Helpers needed must be between 1 and 200.");

        var project = await db.ServiceProjects
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == projectId);

        if (project is null)
            return new(false, "This project no longer exists.");

        var slot = new Slot
        {
            ServiceProjectId = projectId,
            StartTime = project.Date.Date.Add(form.StartTime.Value.ToTimeSpan()),
            EndTime = project.Date.Date.Add(form.EndTime.Value.ToTimeSpan()),
            Capacity = form.Capacity
        };

        // Prevent overlapping slots within the same project.
        var hasOverlap = await db.Slots.AnyAsync(s =>
            s.ServiceProjectId == projectId &&
            s.StartTime < slot.EndTime &&
            s.EndTime > slot.StartTime);

        if (hasOverlap)
        {
            return new(false,
                "This time slot overlaps with an existing slot.");
        }

        return await SaveAsync(
            () => db.Slots.Add(slot),
            () => new ServiceResult(true,
                $"Added the {form.StartTime:HH:mm}–{form.EndTime:HH:mm} slot.",
                slot.Id),
            "adding the time slot");
    }

    /// <summary>
    /// Updates an existing time slot while preserving volunteer sign-ups.
    /// </summary>
    public async Task<ServiceResult> UpdateSlotAsync(
        int projectId, int slotId, SlotForm form)
    {
        if (form.StartTime is null || form.EndTime is null)
            return new(false, "Please pick a start and end time.");

        if (form.EndTime <= form.StartTime)
            return new(false, "The end time must be after the start time.");

        if (form.Capacity is < 1 or > 200)
            return new(false, "Helpers needed must be between 1 and 200.");

        var slot = await db.Slots
            .Include(s => s.ServiceProject)
            .FirstOrDefaultAsync(s =>
                s.Id == slotId &&
                s.ServiceProjectId == projectId);

        if (slot is null || slot.ServiceProject is null)
            return new(false, "This time slot no longer exists.");

        // Protect volunteers who have already registered.
        var signUpCount = await db.Entry(slot)
            .Collection(s => s.SignUps)
            .Query()
            .CountAsync();

        if (form.Capacity < signUpCount)
        {
            return new(false,
                $"Capacity cannot be lower than the {signUpCount} existing sign-ups.");
        }

        var startTime = slot.ServiceProject.Date.Date
            .Add(form.StartTime.Value.ToTimeSpan());

        var endTime = slot.ServiceProject.Date.Date
            .Add(form.EndTime.Value.ToTimeSpan());

        // Check for overlaps, excluding the slot being edited.
        var hasOverlap = await db.Slots.AnyAsync(s =>
            s.ServiceProjectId == projectId &&
            s.Id != slotId &&
            s.StartTime < endTime &&
            s.EndTime > startTime);

        if (hasOverlap)
        {
            return new(false,
                "This time slot overlaps with another slot.");
        }

        return await SaveAsync(
            () =>
            {
                slot.StartTime = startTime;
                slot.EndTime = endTime;
                slot.Capacity = form.Capacity;
            },
            () => new ServiceResult(
                true, "The time slot was updated successfully.", slot.Id),
            "updating the time slot");
    }

    /// <summary>Removes a slot and its associated sign-ups.</summary>
    public async Task<ServiceResult> RemoveSlotAsync(int slotId)
    {
        var slot = await db.Slots
            .FirstOrDefaultAsync(s => s.Id == slotId);

        if (slot is null)
            return new(false, "This time slot was already removed.");

        return await SaveAsync(
            () => db.Slots.Remove(slot),
            () => new ServiceResult(true, "The time slot was removed."),
            "removing the time slot");
    }

    /// <summary>
    /// Saves database changes and handles database errors gracefully.
    /// </summary>
    private async Task<ServiceResult> SaveAsync(
        Action change,
        Func<ServiceResult> onSuccess,
        string what)
    {
        try
        {
            change();
            await db.SaveChangesAsync();
            return onSuccess();
        }
        catch (DbUpdateException ex)
        {
            logger.LogError(ex, "Database error while {Action}", what);
            db.ChangeTracker.Clear();

            return new(false,
                $"Something went wrong while {what}. Please try again.");
        }
    }
}
