using System.ComponentModel.DataAnnotations;

namespace ServeTogether.Models;

/// <summary>
/// The "Add a time slot" form on the leader's edit page. Times only;
/// the date always comes from the project the slot belongs to.
/// </summary>
public class SlotForm : IValidatableObject
{
    [Required(ErrorMessage = "Please pick a start time.")]
    public TimeOnly? StartTime { get; set; }

    [Required(ErrorMessage = "Please pick an end time.")]
    public TimeOnly? EndTime { get; set; }

    [Range(1, 200, ErrorMessage = "Helpers needed must be between 1 and 200.")]
    public int Capacity { get; set; } = 5;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StartTime is not null && EndTime is not null && EndTime <= StartTime)
        {
            yield return new ValidationResult(
                "The end time must be after the start time.",
                new[] { nameof(EndTime) });
        }
    }
}
