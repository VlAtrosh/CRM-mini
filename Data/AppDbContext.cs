using Microsoft.EntityFrameworkCore;
using MiniCrm.Models;

namespace MiniCrm.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Client> Clients => Set<Client>();
    public DbSet<Deal> Deals => Set<Deal>();
    public DbSet<AccessIp> AccessIps => Set<AccessIp>();
    public DbSet<ImportRun> ImportRuns => Set<ImportRun>();
    public DbSet<ImportError> ImportErrors => Set<ImportError>();
    public DbSet<Note> Notes => Set<Note>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.Entity<Client>().Property(c => c.Id).ValueGeneratedNever();
        mb.Entity<Deal>().Property(d => d.Id).ValueGeneratedNever();
        mb.Entity<AccessIp>().Property(a => a.Id).ValueGeneratedNever();
        mb.Entity<ImportRun>().Property(r => r.Id).ValueGeneratedOnAdd();
        mb.Entity<ImportError>().Property(e => e.Id).ValueGeneratedOnAdd();

        mb.Entity<Deal>()
            .HasOne(d => d.Client)
            .WithMany(c => c.Deals)
            .HasForeignKey(d => d.ClientId)
            .OnDelete(DeleteBehavior.Restrict);

        mb.Entity<ImportRun>()
            .HasMany(r => r.Errors)
            .WithOne(e => e.Run)
            .HasForeignKey(e => e.RunId)
            .OnDelete(DeleteBehavior.Cascade);

        mb.Entity<Note>()
            .HasOne(n => n.Client).WithMany(c => c.Notes)
            .HasForeignKey(n => n.ClientId)
            .OnDelete(DeleteBehavior.Cascade);

        mb.Entity<Note>()
            .HasOne(n => n.Deal).WithMany(d => d.Notes)
            .HasForeignKey(n => n.DealId)
            .OnDelete(DeleteBehavior.SetNull);

        mb.Entity<AuditLog>().HasIndex(a => a.At);
    }
}