using System.ComponentModel.DataAnnotations;

namespace ServeTogether.Models;

/// <summary>
/// What a leader fills in on the create/edit project page.
/// Kept separate from <see cref="ServiceProject"/> so the form can never
/// overwrite fields like Id or CreatedById (over-posting protection).
/// </summary>
public class ProjectForm : IValidatableObject
{
    [Required(ErrorMessage = "Please give the project a title.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "The title must be between 3 and 100 characters.")]
    public string Title { get; set; } = string.Empty;

    [StringLength(2000, ErrorMessage = "The description can be at most 2000 characters.")]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Please say where the project takes place.")]
    [StringLength(200, ErrorMessage = "The location can be at most 200 characters.")]
    public string Location { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please pick a date.")]
    public DateTime? Date { get; set; }

    /// <summary>
    /// True on the create page. New projects can't be dated in the past;
    /// existing ones can, so a leader can still fix a typo after the event.
    /// </summary>
    public bool IsNew { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (IsNew && Date is not null && Date.Value.Date < DateTime.Today)
        {
            yield return new ValidationResult(
                "A new project can't be scheduled in the past.",
                new[] { nameof(Date) });
        }
    }

    public static ProjectForm FromProject(ServiceProject project) => new()
    {
        Title = project.Title,
        Description = project.Description,
        Location = project.Location,
        Date = project.Date,
        IsNew = false
    };
}
