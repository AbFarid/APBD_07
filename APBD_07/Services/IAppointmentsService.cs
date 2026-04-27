using APBD_07.DTOs;

namespace APBD_07.Services;

public interface IAppointmentsService {
    Task<IEnumerable<AppointmentListDto>> GetAllAppointmentsAsync(string? status, string? patientLastName);
    Task<AppointmentDetailsDto?> GetAppointmentByIdAsync(int id);
    Task<int> CreateAppointmentAsync(CreateAppointmentRequestDto dto);
    Task UpdateAppointmentAsync(int id, UpdateAppointmentRequestDto dto);
    Task DeleteAppointmentAsync(int id);
}