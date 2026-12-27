using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;

namespace EmployeeManagement.Models
{
    public class NewEmployeeDB : IdentityDbContext<IdentityUser>
    {
        public NewEmployeeDB(DbContextOptions<NewEmployeeDB> options)
            : base(options)
        {

        }

        public DbSet<Employee> Employees { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<IdentityUser>(user =>
            {
                user.ToTable("Users", "dbo", table =>
                    table.HasCheckConstraint("CK_Users_role", "[role] IN ('admin', 'member')"));
                user.Property<string>("role")
                    .HasMaxLength(6)
                    .IsRequired()
                    .HasDefaultValue("member");
            });
            modelBuilder.Seed();
        }
    }
}
