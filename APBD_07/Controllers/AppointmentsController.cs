using Microsoft.AspNetCore.Mvc;
using APBD_07.DTOs;
using APBD_07.Services;

namespace APBD_07.Controllers {
    [Route("api/[controller]")]
    [ApiController]
    public class AppointmentsController(IAppointmentsService appointmentsService) : ControllerBase {

        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] string? status, [FromQuery] string? patientLastName) {
            var appointments = await appointmentsService.GetAllAppointmentsAsync(status, patientLastName);
            return Ok(appointments);
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id) {
            var appointment = await appointmentsService.GetAppointmentByIdAsync(id);
            if (appointment == null) return NotFound($"Appointment {id} not found.");
            return Ok(appointment);
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateAppointmentRequestDto dto) {
            try {
                var newId = await appointmentsService.CreateAppointmentAsync(dto);
                return CreatedAtAction(nameof(GetById), new { id = newId }, null);
            }
            catch (ArgumentException ex) { return BadRequest(ex.Message); }
            catch (InvalidOperationException ex) { return Conflict(ex.Message); }
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateAppointmentRequestDto dto) {
            try {
                await appointmentsService.UpdateAppointmentAsync(id, dto);
                return Ok();
            }
            catch (KeyNotFoundException ex) { return NotFound(ex.Message); }
            catch (ArgumentException ex) { return BadRequest(ex.Message); }
            catch (InvalidOperationException ex) { return Conflict(ex.Message); }
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id) {
            try {
                await appointmentsService.DeleteAppointmentAsync(id);
                return NoContent();
            }
            catch (KeyNotFoundException ex) { return NotFound(ex.Message); }
            catch (InvalidOperationException ex) { return Conflict(ex.Message); }
        }
    }
}