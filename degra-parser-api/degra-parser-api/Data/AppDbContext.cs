namespace degra_parser_api.Data
{
    using Microsoft.EntityFrameworkCore;
    using System.Text.Json;
    using degra_parser_api.Models;

    public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
    {
        public DbSet<Schedule> Schedules => Set<Schedule>();
        public DbSet<Semester> Semesters => Set<Semester>();
        public DbSet<AcademicDay> AcademicDays => Set<AcademicDay>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Schedule>(e =>
            {
                e.ToTable("schedules");
                e.HasKey(v => v.Id);
                // One row per PDF: discovery and sync both upsert by it
                e.HasIndex(v => v.SourceUrl).IsUnique();
                e.Property(v => v.Data)
                    .HasColumnType("jsonb")
                    .HasConversion(
                        s => JsonSerializer.Serialize(s, JsonOpts.Default),
                        j => JsonSerializer.Deserialize<degra.parser.Schedule>(j, JsonOpts.Default)!);
            });

            // Academic calendar (docs/04 §4.3), filled from Calendar/*.json by CalendarSeeder.
            modelBuilder.Entity<Semester>(e =>
            {
                e.ToTable("semesters");
                e.HasKey(s => s.Id);
                e.HasMany(s => s.Days)
                    .WithOne()
                    .HasForeignKey(d => d.SemesterId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<AcademicDay>(e =>
            {
                e.ToTable("academic_days");
                e.HasKey(d => d.Date);           // one row per date: a day belongs to one semester only
                e.HasIndex(d => d.SemesterId);   // "all days of a semester" (endpoint, seeder)
                // Enums as their names ("Classes", "Both"), not numbers: readable, and safe if the enum is reordered.
                e.Property(d => d.Kind).HasConversion<string>();
                e.Property(d => d.WeekType).HasConversion<string>();
            });
        }
    }

    public static class JsonOpts
    {
        public static readonly JsonSerializerOptions Default = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };
    }
}
