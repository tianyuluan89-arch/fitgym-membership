using FitGym.Models;
using Microsoft.EntityFrameworkCore;

namespace FitGym.Data
{
    public class FitGymDbContext : DbContext
    {
        public FitGymDbContext(DbContextOptions<FitGymDbContext> options) : base(options)
        {
        }

        public DbSet<Member> Members => Set<Member>();
        public DbSet<Trainer> Trainers => Set<Trainer>();
        public DbSet<MembershipPlan> MembershipPlans => Set<MembershipPlan>();
        public DbSet<Subscription> Subscriptions => Set<Subscription>();
        public DbSet<Payment> Payments => Set<Payment>();
        public DbSet<WorkoutClass> WorkoutClasses => Set<WorkoutClass>();
        public DbSet<Booking> Bookings => Set<Booking>();
        public DbSet<Attendance> Attendances => Set<Attendance>();
        public DbSet<UserAccount> UserAccounts => Set<UserAccount>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Member>(entity =>
            {
                entity.Property(m => m.FullName).IsRequired().HasMaxLength(120);
                entity.Property(m => m.Email).IsRequired().HasMaxLength(200);
                entity.HasIndex(m => m.Email).IsUnique();
                entity.Property(m => m.Phone).HasMaxLength(30);
                entity.Property(m => m.Status).IsRequired().HasMaxLength(20);
            });

            modelBuilder.Entity<Trainer>(entity =>
            {
                entity.Property(t => t.FullName).IsRequired().HasMaxLength(120);
                entity.Property(t => t.Email).IsRequired().HasMaxLength(200);
                entity.Property(t => t.Specialty).HasMaxLength(120);
                entity.Property(t => t.Status).IsRequired().HasMaxLength(20);
            });

            modelBuilder.Entity<MembershipPlan>(entity =>
            {
                entity.Property(p => p.Name).IsRequired().HasMaxLength(60);
                entity.Property(p => p.Price).HasPrecision(10, 2);
            });

            modelBuilder.Entity<WorkoutClass>(entity =>
            {
                entity.Property(c => c.Name).IsRequired().HasMaxLength(120);
                entity.Property(c => c.Status).IsRequired().HasMaxLength(20);
                entity.HasOne(c => c.Trainer)
                    .WithMany(t => t.Classes)
                    .HasForeignKey(c => c.TrainerId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Subscription>(entity =>
            {
                entity.Property(s => s.Status).IsRequired().HasMaxLength(20);
                entity.HasOne(s => s.Member)
                    .WithMany(m => m.Subscriptions)
                    .HasForeignKey(s => s.MemberId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(s => s.Plan)
                    .WithMany(p => p.Subscriptions)
                    .HasForeignKey(s => s.PlanId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Payment>(entity =>
            {
                entity.Property(p => p.Amount).HasPrecision(10, 2);
                entity.Property(p => p.Method).IsRequired().HasMaxLength(30);
                entity.Property(p => p.Status).IsRequired().HasMaxLength(20);
                entity.HasOne(p => p.Subscription)
                    .WithMany(s => s.Payments)
                    .HasForeignKey(p => p.SubscriptionId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<Booking>(entity =>
            {
                entity.Property(b => b.Status).IsRequired().HasMaxLength(20);
                entity.HasOne(b => b.Member)
                    .WithMany()
                    .HasForeignKey(b => b.MemberId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(b => b.WorkoutClass)
                    .WithMany(c => c.Bookings)
                    .HasForeignKey(b => b.ClassId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasIndex(b => new { b.MemberId, b.ClassId });
            });

            modelBuilder.Entity<UserAccount>(entity =>
            {
                entity.Property(a => a.Email).IsRequired().HasMaxLength(200);
                entity.HasIndex(a => a.Email).IsUnique();
                entity.Property(a => a.PasswordHash).IsRequired().HasMaxLength(256);
                entity.Property(a => a.Role).IsRequired().HasMaxLength(20);
                entity.HasOne(a => a.Member)
                    .WithMany()
                    .HasForeignKey(a => a.MemberId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<Attendance>(entity =>
            {
                entity.Property(a => a.Status).IsRequired().HasMaxLength(20);
                entity.HasOne(a => a.Member)
                    .WithMany()
                    .HasForeignKey(a => a.MemberId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(a => a.WorkoutClass)
                    .WithMany()
                    .HasForeignKey(a => a.ClassId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasIndex(a => new { a.MemberId, a.ClassId });
            });
        }
    }
}
