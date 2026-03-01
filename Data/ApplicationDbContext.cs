// Data/ApplicationDbContext.cs
using Microsoft.EntityFrameworkCore;
using VendorOnboardingSystem.Models;

namespace VendorOnboardingSystem.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Vendor> Vendors { get; set; }
        public DbSet<VendorBank> VendorBanks { get; set; }
        public DbSet<VendorDocument> VendorDocuments { get; set; }
        public DbSet<AdminUser> AdminUsers { get; set; }
        public DbSet<RegistrationInvitation> RegistrationInvitations { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Add unique index on Token
            modelBuilder.Entity<RegistrationInvitation>()
                .HasIndex(r => r.Token)
                .IsUnique();
        }
    }
}