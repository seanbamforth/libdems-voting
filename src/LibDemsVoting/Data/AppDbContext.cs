using Microsoft.EntityFrameworkCore;

namespace LibDemsVoting.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Selection> Selections => Set<Selection>();
    public DbSet<Candidate> Candidates => Set<Candidate>();
    public DbSet<Voter> Voters => Set<Voter>();
    public DbSet<Ballot> Ballots => Set<Ballot>();
    public DbSet<AppSetting> Settings => Set<AppSetting>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<AppUser>().HasIndex(u => u.Email).IsUnique();

        b.Entity<Selection>()
            .HasOne(s => s.ReturningOfficer).WithMany()
            .HasForeignKey(s => s.ReturningOfficerId)
            .OnDelete(DeleteBehavior.Restrict);

        b.Entity<Voter>().HasIndex(v => v.Token).IsUnique();
        b.Entity<Voter>().HasIndex(v => new { v.SelectionId, v.Email }).IsUnique();

        b.Entity<Ballot>().HasIndex(x => x.SelectionId);
    }
}
