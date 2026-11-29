using System.Globalization;
using HomeServices.Api.Data;
using HomeServices.Api.Dtos;
using HomeServices.Api.Extensions;
using HomeServices.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.Api.Controllers;

// The logged-in provider manages his weekly working hours.
[ApiController]
[Route("api/providers/me/availability")]
[Authorize(Roles = "Provider")]
public class MyAvailabilityController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetMine()
    {
        var uid = User.GetUserId();
        var slots = await db.Set<ProviderAvailability>().AsNoTracking()
            .Where(a => a.ProviderId == uid)
            .OrderBy(a => a.DayOfWeek).ThenBy(a => a.StartTime)
            .ToListAsync();

        return Ok(slots.Select(a => new
        {
            a.Id,
            a.DayOfWeek,
            StartTime = a.StartTime.ToString("HH:mm"),
            EndTime = a.EndTime.ToString("HH:mm")
        }));
    }

    // Replaces the whole weekly schedule.
    [HttpPut]
    public async Task<IActionResult> Replace(SetAvailabilityDto dto)
    {
        var uid = User.GetUserId();
        var parsed = new List<(byte Day, TimeOnly Start, TimeOnly End)>();

        foreach (var s in dto.Slots)
        {
            if (!TryParseTime(s.StartTime, out var start) || !TryParseTime(s.EndTime, out var end))
                return BadRequest(new { message = "Time must be in HH:mm format, for example 08:00." });

            if (end <= start)
                return BadRequest(new { message = $"End time must be after start time (day {s.DayOfWeek})." });

            parsed.Add(((byte)s.DayOfWeek, start, end));
        }

        // No overlapping slots in the same day
        foreach (var day in parsed.GroupBy(p => p.Day))
        {
            var ordered = day.OrderBy(p => p.Start).ToList();
            for (var i = 1; i < ordered.Count; i++)
            {
                if (ordered[i].Start < ordered[i - 1].End)
                    return BadRequest(new { message = $"Overlapping time slots on day {day.Key}." });
            }
        }

        var existing = await db.Set<ProviderAvailability>().Where(a => a.ProviderId == uid).ToListAsync();
        db.Set<ProviderAvailability>().RemoveRange(existing);
        db.Set<ProviderAvailability>().AddRange(parsed.Select(p => new ProviderAvailability
        {
            ProviderId = uid,
            DayOfWeek = p.Day,
            StartTime = p.Start,
            EndTime = p.End
        }));

        await db.SaveChangesAsync();
        return Ok(new { message = "Availability updated.", count = parsed.Count });
    }

    private static bool TryParseTime(string value, out TimeOnly time) =>
        TimeOnly.TryParseExact(value, new[] { "HH:mm", "H:mm", "HH:mm:ss" },
            CultureInfo.InvariantCulture, DateTimeStyles.None, out time);
}
