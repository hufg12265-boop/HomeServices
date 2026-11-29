using HomeServices.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace HomeServices.Api.Data;

// The Bookings table has a trigger (a provider cannot have overlapping bookings).
// SQL Server does not allow EF's default OUTPUT clause on tables with triggers,
// so we turn it off for this table only.
public partial class AppDbContext
{
    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Booking>(entity =>
        {
            entity.ToTable(tb => tb.UseSqlOutputClause(false));
        });
    }
}
