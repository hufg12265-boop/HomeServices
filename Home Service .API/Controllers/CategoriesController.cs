using HomeServices.Api.Data;
using HomeServices.Api.Dtos;
using HomeServices.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.Api.Controllers;

[ApiController]
[Route("api/categories")]
public class CategoriesController(AppDbContext db) : ControllerBase
{
    // Public: active categories for customers
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> GetActive() =>
        Ok(await db.ServiceCategories.AsNoTracking()
            .Where(c => c.IsActive == true)
            .OrderBy(c => c.Name)
            .Select(c => new { c.Id, c.Name, c.Description })
            .ToListAsync());

    // Admin: all categories including inactive
    [HttpGet("all")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetAll() =>
        Ok(await db.ServiceCategories.AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new { c.Id, c.Name, c.Description, c.IsActive })
            .ToListAsync());

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(CategoryDto dto)
    {
        var name = dto.Name.Trim();
        if (await db.ServiceCategories.AnyAsync(c => c.Name == name))
            return Conflict(new { message = "A category with this name already exists." });

        var category = new ServiceCategory { Name = name, Description = dto.Description, IsActive = true };
        db.ServiceCategories.Add(category);
        await db.SaveChangesAsync();
        return Ok(new { category.Id, category.Name });
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(int id, CategoryDto dto)
    {
        var category = await db.ServiceCategories.FindAsync(id);
        if (category is null) return NotFound();

        var name = dto.Name.Trim();
        if (await db.ServiceCategories.AnyAsync(c => c.Name == name && c.Id != id))
            return Conflict(new { message = "A category with this name already exists." });

        category.Name = name;
        category.Description = dto.Description;
        category.IsActive = dto.IsActive;
        await db.SaveChangesAsync();
        return Ok(new { message = "Category updated." });
    }
}
