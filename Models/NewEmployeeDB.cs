using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;

namespace EmployeeManagement.Models
{
    public class NewEmployeeDB : IdentityDbContext<IdentityUser>
    {
        public const string RegistrationNameHash = "registration_name_hash";
        public const string RegistrationIndex = "UX_Users_RegistrationName_Email";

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
                user.Property<byte>("2FA").HasDefaultValue((byte)1);
                user.Property<string>("ip_address").HasColumnType("varchar(255)").IsRequired(false);
                user.Property<System.DateTime?>("ip_created").HasColumnType("datetime");
                user.Property<string>("generated_otp").HasColumnType("varchar(64)").IsRequired(false);
                user.Property<System.DateTime?>("otp_expires").HasColumnType("datetime");
                user.Property<string>(RegistrationNameHash).HasColumnType("varchar(64)").IsRequired(false);
                user.HasIndex(RegistrationNameHash, nameof(IdentityUser.NormalizedEmail))
                    .HasDatabaseName(RegistrationIndex)
                    .IsUnique()
                    .HasFilter("[registration_name_hash] IS NOT NULL AND [NormalizedEmail] IS NOT NULL");
            });
            modelBuilder.Seed();
        }
    }
}
