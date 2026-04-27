using System.Data;
using Microsoft.Data.SqlClient;
using APBD_07.DTOs;

namespace APBD_07.Services;

public class AppointmentsService(IConfiguration configuration) : IAppointmentsService {
    private readonly string _connectionString = configuration.GetConnectionString("DefaultConnection")!;

    public async Task<IEnumerable<AppointmentListDto>> GetAllAppointmentsAsync(string? status, string? patientLastName) {
        var query = """
            SELECT
                a.IdAppointment,
                a.AppointmentDate,
                a.Status,
                a.Reason,
                p.FirstName + N' ' + p.LastName AS PatientFullName,
                p.Email AS PatientEmail
            FROM Appointments a
            JOIN Patients p ON p.IdPatient = a.IdPatient
            WHERE (@Status IS NULL OR a.Status = @Status)
              AND (@PatientLastName IS NULL OR p.LastName = @PatientLastName)
            ORDER BY a.AppointmentDate;
            """;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(query, connection);
        command.Parameters.Add("@Status", SqlDbType.NVarChar).Value = (object?)status ?? DBNull.Value;
        command.Parameters.Add("@PatientLastName", SqlDbType.NVarChar).Value = (object?)patientLastName ?? DBNull.Value;

        await using var reader = await command.ExecuteReaderAsync();

        var appointments = new List<AppointmentListDto>();
        while (await reader.ReadAsync()) {
            appointments.Add(new AppointmentListDto {
                IdAppointment = reader.GetInt32(0),
                AppointmentDate = reader.GetDateTime(1),
                Status = reader.GetString(2),
                Reason = reader.GetString(3),
                PatientFullName = reader.GetString(4),
                PatientEmail = reader.GetString(5),
            });
        }

        return appointments;
    }

    public async Task<AppointmentDetailsDto?> GetAppointmentByIdAsync(int id) {
        var query = """
            SELECT
                a.IdAppointment,
                a.AppointmentDate,
                a.Status,
                a.Reason,
                a.InternalNotes,
                a.CreatedAt,
                p.FirstName + N' ' + p.LastName AS PatientFullName,
                p.Email AS PatientEmail,
                p.PhoneNumber AS PatientPhoneNumber,
                d.FirstName + N' ' + d.LastName AS DoctorFullName,
                s.Name AS DoctorSpecialization
            FROM Appointments a
            JOIN Patients p ON p.IdPatient = a.IdPatient
            JOIN Doctors d ON d.IdDoctor = a.IdDoctor
            JOIN Specializations s ON s.IdSpecialization = d.IdSpecialization
            WHERE a.IdAppointment = @IdAppointment;
            """;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand(query, connection);
        command.Parameters.Add("@IdAppointment", SqlDbType.Int).Value = id;

        await using var reader = await command.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
            return null;

        return new AppointmentDetailsDto {
            IdAppointment = reader.GetInt32(0),
            AppointmentDate = reader.GetDateTime(1),
            Status = reader.GetString(2),
            Reason = reader.GetString(3),
            InternalNotes = reader.IsDBNull(4) ? null : reader.GetString(4),
            CreatedAt = reader.GetDateTime(5),
            PatientFullName = reader.GetString(6),
            PatientEmail = reader.GetString(7),
            PatientPhoneNumber = reader.GetString(8),
            DoctorFullName = reader.GetString(9),
            DoctorSpecialization = reader.GetString(10),
        };
    }

    public async Task<int> CreateAppointmentAsync(CreateAppointmentRequestDto dto) {
        if (dto.AppointmentDate < DateTime.UtcNow)
            throw new ArgumentException("Appointment date cannot be in the past.");

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        await using var checkPatient = new SqlCommand(
            "SELECT COUNT(1) FROM Patients WHERE IdPatient = @Id AND IsActive = 1;", connection
        );
        checkPatient.Parameters.Add("@Id", SqlDbType.Int).Value = dto.IdPatient;
        if (Convert.ToInt32(await checkPatient.ExecuteScalarAsync()) == 0)
            throw new ArgumentException("Patient does not exist or is inactive.");

        await using var checkDoctor = new SqlCommand(
            "SELECT COUNT(1) FROM Doctors WHERE IdDoctor = @Id AND IsActive = 1;", connection
        );
        checkDoctor.Parameters.Add("@Id", SqlDbType.Int).Value = dto.IdDoctor;
        if (Convert.ToInt32(await checkDoctor.ExecuteScalarAsync()) == 0)
            throw new ArgumentException("Doctor does not exist or is inactive.");

        await using var checkConflict = new SqlCommand(
            "SELECT COUNT(1) FROM Appointments WHERE IdDoctor = @IdDoctor AND AppointmentDate = @Date AND Status = 'Scheduled';",
            connection
        );
        checkConflict.Parameters.Add("@IdDoctor", SqlDbType.Int).Value = dto.IdDoctor;
        checkConflict.Parameters.Add("@Date", SqlDbType.DateTime2).Value = dto.AppointmentDate;
        if (Convert.ToInt32(await checkConflict.ExecuteScalarAsync()) > 0)
            throw new InvalidOperationException("Doctor already has a scheduled appointment at this time.");

        await using var insert = new SqlCommand("""
            INSERT INTO Appointments (IdPatient, IdDoctor, AppointmentDate, Status, Reason)
            OUTPUT INSERTED.IdAppointment
            VALUES (@IdPatient, @IdDoctor, @AppointmentDate, 'Scheduled', @Reason);
            """,
            connection
        );
        insert.Parameters.Add("@IdPatient", SqlDbType.Int).Value = dto.IdPatient;
        insert.Parameters.Add("@IdDoctor", SqlDbType.Int).Value = dto.IdDoctor;
        insert.Parameters.Add("@AppointmentDate", SqlDbType.DateTime2).Value = dto.AppointmentDate;
        insert.Parameters.Add("@Reason", SqlDbType.NVarChar).Value = dto.Reason;

        return Convert.ToInt32(await insert.ExecuteScalarAsync());
    }

    public async Task UpdateAppointmentAsync(int id, UpdateAppointmentRequestDto dto) {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        await using var checkAppointment = new SqlCommand(
            "SELECT Status, AppointmentDate FROM Appointments WHERE IdAppointment = @Id;",
            connection
        );
        checkAppointment.Parameters.Add("@Id", SqlDbType.Int).Value = id;

        await using var reader = await checkAppointment.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            throw new KeyNotFoundException("Appointment not found.");

        var currentStatus = reader.GetString(0);
        var currentDate = reader.GetDateTime(1);
        await reader.CloseAsync();

        if (currentStatus == "Completed" && dto.AppointmentDate != currentDate)
            throw new InvalidOperationException("Cannot change the date of a completed appointment.");

        await using var checkPatient = new SqlCommand(
            "SELECT COUNT(1) FROM Patients WHERE IdPatient = @Id AND IsActive = 1;",
            connection
        );
        checkPatient.Parameters.Add("@Id", SqlDbType.Int).Value = dto.IdPatient;
        if (Convert.ToInt32(await checkPatient.ExecuteScalarAsync()) == 0)
            throw new ArgumentException("Patient does not exist or is inactive.");

        await using var checkDoctor = new SqlCommand(
            "SELECT COUNT(1) FROM Doctors WHERE IdDoctor = @Id AND IsActive = 1;",
            connection
        );
        checkDoctor.Parameters.Add("@Id", SqlDbType.Int).Value = dto.IdDoctor;
        if (Convert.ToInt32(await checkDoctor.ExecuteScalarAsync()) == 0)
            throw new ArgumentException("Doctor does not exist or is inactive.");

        if (dto.AppointmentDate != currentDate) {
            await using var checkConflict = new SqlCommand(
                "SELECT COUNT(1) FROM Appointments WHERE IdDoctor = @IdDoctor AND AppointmentDate = @Date AND Status = 'Scheduled' AND IdAppointment != @Id;",
                connection
            );
            checkConflict.Parameters.Add("@IdDoctor", SqlDbType.Int).Value = dto.IdDoctor;
            checkConflict.Parameters.Add("@Date", SqlDbType.DateTime2).Value = dto.AppointmentDate;
            checkConflict.Parameters.Add("@Id", SqlDbType.Int).Value = id;
            if (Convert.ToInt32(await checkConflict.ExecuteScalarAsync()) > 0)
                throw new InvalidOperationException("Doctor already has a scheduled appointment at this time.");
        }

        await using var update = new SqlCommand("""
            UPDATE Appointments
            SET IdPatient = @IdPatient,
                IdDoctor = @IdDoctor,
                AppointmentDate = @AppointmentDate,
                Status = @Status,
                Reason = @Reason,
                InternalNotes = @InternalNotes
            WHERE IdAppointment = @Id;
            """,
            connection
        );
        update.Parameters.Add("@IdPatient", SqlDbType.Int).Value = dto.IdPatient;
        update.Parameters.Add("@IdDoctor", SqlDbType.Int).Value = dto.IdDoctor;
        update.Parameters.Add("@AppointmentDate", SqlDbType.DateTime2).Value = dto.AppointmentDate;
        update.Parameters.Add("@Status", SqlDbType.NVarChar).Value = dto.Status;
        update.Parameters.Add("@Reason", SqlDbType.NVarChar).Value = dto.Reason;
        update.Parameters.Add("@InternalNotes", SqlDbType.NVarChar).Value = (object?)dto.InternalNotes ?? DBNull.Value;
        update.Parameters.Add("@Id", SqlDbType.Int).Value = id;

        await update.ExecuteNonQueryAsync();
    }

    public async Task DeleteAppointmentAsync(int id) {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        await using var checkAppointment = new SqlCommand(
            "SELECT Status FROM Appointments WHERE IdAppointment = @Id;",
            connection
        );
        checkAppointment.Parameters.Add("@Id", SqlDbType.Int).Value = id;

        var status = await checkAppointment.ExecuteScalarAsync() as string;
        if (status == null)
            throw new KeyNotFoundException("Appointment not found.");
        if (status == "Completed")
            throw new InvalidOperationException("Cannot delete a completed appointment.");

        await using var delete = new SqlCommand(
            "DELETE FROM Appointments WHERE IdAppointment = @Id;",
            connection
        );
        delete.Parameters.Add("@Id", SqlDbType.Int).Value = id;
        await delete.ExecuteNonQueryAsync();
    }
}
