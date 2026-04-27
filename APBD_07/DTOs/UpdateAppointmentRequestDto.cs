using System.ComponentModel.DataAnnotations;

namespace APBD_07.DTOs;

public class UpdateAppointmentRequestDto {

    [Required]
    public int IdPatient { get; set; }

    [Required]
    public int IdDoctor { get; set; }

    [Required]
    public DateTime AppointmentDate { get; set; }

    [Required]
    [AllowedValues("Scheduled", "Completed", "Cancelled")]
    public string Status { get; set; } = string.Empty;

    [Required]
    [MaxLength(250)]
    public string Reason { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? InternalNotes { get; set; }
}