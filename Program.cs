using System;
using EmployeeManagement.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace EmployeeManagement
{
    public class Program
    {
        public static void Main(string[] args)
        {
            CreateHostBuilder(args).Build().Run();
        }

        public static IHostBuilder CreateHostBuilder(string[] args) =>
            Host.CreateDefaultBuilder(args)
                .ConfigureWebHostDefaults(webBuilder =>
                {
                    webBuilder.ConfigureServices((context, services) =>
                    {
                        string connectionString = context.Configuration
                            .GetConnectionString("EmployeeDBConnection");

                        if (string.IsNullOrWhiteSpace(connectionString))
                        {
                            throw new InvalidOperationException(
                                "Connection string 'EmployeeDBConnection' is not configured.");
                        }

                        services.AddDbContext<NewEmployeeDB>(options =>
                            options.UseSqlServer(connectionString));
                        services.AddIdentity<IdentityUser, IdentityRole>(options =>
                            {
                                options.Password.RequiredLength = 8;
                                options.Password.RequireDigit = true;
                                options.Password.RequireLowercase = true;
                                options.Password.RequireUppercase = true;
                                options.Password.RequireNonAlphanumeric = true;
                                options.User.RequireUniqueEmail = false;
                                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                                options.Lockout.MaxFailedAccessAttempts = 5;
                                options.Lockout.AllowedForNewUsers = true;
                            })
                            .AddEntityFrameworkStores<NewEmployeeDB>()
                            .AddDefaultTokenProviders();
                        services.ConfigureApplicationCookie(options =>
                        {
                            options.LoginPath = "/Account/Login";
                            options.AccessDeniedPath = "/Account/AccessDenied";
                        });
                        services.AddScoped<IEmployeeRepository, SQLEmployeeRepository>();
                        services.AddControllersWithViews();
                        services.AddMemoryCache();
                        services.AddSingleton<IOtpMailSender, SmtpOtpMailSender>();
                        services.AddSingleton<EmailOtp>();
                        services.AddSingleton<IPasswordResetMailSender, SmtpOtpMailSender>();
                        services.AddSingleton<PasswordRecovery>();
                        services.AddHostedService(provider => provider.GetRequiredService<PasswordRecovery>());
                    });

                    webBuilder.Configure(app =>
                    {
                        app.UseStaticFiles();
                        app.UseRouting();
                        app.UseAuthentication();
                        app.UseAuthorization();
                        app.UseEndpoints(endpoints =>
                            endpoints.MapControllerRoute(
                                name: "default",
                                pattern: "{controller=Home}/{action=Index}/{id?}"));
                    });
                });
    }
}
