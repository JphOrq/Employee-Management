using EmployeeManagement.Models;
using EmployeeManagement.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System;
using System.IO;

namespace EmployeeManagement.Controllers
{
    [Authorize]
    public class HomeController : Controller
    {
        private readonly IEmployeeRepository _employeeRepository;
        private readonly IWebHostEnvironment hostingEnvironment;

        public object Photos { get; private set; }

        public HomeController(
            IEmployeeRepository employeeRepository,
            IWebHostEnvironment hostingEnvironment)
        {
            _employeeRepository = employeeRepository;
            this.hostingEnvironment = hostingEnvironment;
        }

        public IActionResult Index()
        {
            var employees = _employeeRepository.GetAllEmployee();

            return View(employees);
        }

        public ViewResult Details(int? id)
        {
            if (!id.HasValue)
            {
                Response.StatusCode = 404;
                return View("EmployeeNotFound", 0);
            }

            Employee model = _employeeRepository.GetEmployee(id.Value);

            if (model == null)
            {
                Response.StatusCode = 404;
                return View("EmployeeNotFound", id.Value);
            }

            HomeDetailsViewModel homeDetailsViewModel =
                new HomeDetailsViewModel()
                {
                    Employee = model,
                    PageTitle = "Employee Details"
                };

            return View(homeDetailsViewModel);
        }

        [HttpGet]
        public ViewResult Create(int id)
        {
            return View();
        }

        [HttpPost]
        public IActionResult Create(EmployeeCreateViewModel model)
        {
            if (ModelState.IsValid)
            {
                if (model.Department == Dept.None)
                {
                    ModelState.AddModelError(
                        "Department",
                        "Invalid option selected!");

                    return View(model);
                }

                string uniqueFileName =
                    ProcessUploadedFiles(model.Photos);

                Employee newEmployee = new Employee
                {
                    FirstName = model.FirstName,
                    MiddleName = model.MiddleName,
                    LastName = model.LastName,
                    Address = model.Address,
                    BirthDate = model.BirthDate,
                    Email = model.Email,
                    Department = model.Department,
                    Salary = model.Salary,
                    PhotoPath = uniqueFileName
                };

                _employeeRepository.Add(newEmployee);

                return RedirectToAction(
                    "Details",
                    new { id = newEmployee.Id });
            }

            return View(model);
        }

        [HttpGet]
        public ViewResult Edit(int id)
        {
            Employee employee =
                _employeeRepository.GetEmployee(id);

            if (employee == null)
            {
                Response.StatusCode = 404;
                return View("EmployeeNotFound", id);
            }

            EmployeeEditViewModel employeeEditViewModel =
                new EmployeeEditViewModel
                {
                    Id = employee.Id,
                    FirstName = employee.FirstName,
                    MiddleName = employee.MiddleName,
                    LastName = employee.LastName,
                    Address = employee.Address,
                    BirthDate = employee.BirthDate,
                    Email = employee.Email,
                    Department = employee.Department,
                    Salary = employee.Salary,
                    ExistingPhotoPath = employee.PhotoPath
                };

            return View(employeeEditViewModel);
        }

        [HttpPost]
        public IActionResult Edit(EmployeeEditViewModel model)
        {
            if (ModelState.IsValid)
            {
                if (model.Department == Dept.None)
                {
                    ModelState.AddModelError(
                        "Department",
                        "Invalid option selected!");

                    return View(model);
                }

                Employee employee =
                    _employeeRepository.GetEmployee(model.Id);

                if (employee == null)
                {
                    return NotFound();
                }

                employee.FirstName = model.FirstName;
                employee.MiddleName = model.MiddleName;
                employee.LastName = model.LastName;
                employee.Address = model.Address;
                employee.BirthDate = model.BirthDate;
                employee.Email = model.Email;
                employee.Department = model.Department;
                employee.Salary = model.Salary;

                string previousPhotoPath = employee.PhotoPath;

                if (model.Photos != null &&
                    model.Photos.Length > 0)
                {
                    string uniqueFileName =
                        ProcessUploadedFiles(model.Photos);

                    employee.PhotoPath = uniqueFileName;
                }

                _employeeRepository.Update(employee);

                if (model.Photos != null &&
                    model.Photos.Length > 0 &&
                    !string.IsNullOrWhiteSpace(previousPhotoPath))
                {
                    string filePath = Path.Combine(
                        hostingEnvironment.WebRootPath,
                        "images",
                        Path.GetFileName(previousPhotoPath));

                    if (System.IO.File.Exists(filePath))
                    {
                        System.IO.File.Delete(filePath);
                    }
                }

                return RedirectToAction("Index");
            }

            return View(model);
        }

        private string ProcessUploadedFiles(IFormFile photo)
        {
            if (photo == null || photo.Length == 0)
            {
                return null;
            }

            string uploadsFolder = Path.Combine(
                hostingEnvironment.WebRootPath,
                "images");

            Directory.CreateDirectory(uploadsFolder);

            string uniqueFileName =
                Guid.NewGuid().ToString() + "_" +
                Path.GetFileName(photo.FileName);

            string filePath = Path.Combine(
                uploadsFolder,
                uniqueFileName);

            using (var fileStream = new FileStream(
                filePath,
                FileMode.CreateNew))
            {
                photo.CopyTo(fileStream);
            }

            return uniqueFileName;
        }

        [HttpGet]
        public ActionResult Delete(int id)
        {
            var employee =
                _employeeRepository.GetEmployee(id);

            if (employee == null)
            {
                Response.StatusCode = 404;
                return View("EmployeeNotFound", id);
            }

            return View(employee);
        }

        [HttpPost]
        public ActionResult DeleteConfirmed(int id)
        {
            var deletedEmployee =
                _employeeRepository.Delete(id);

            if (deletedEmployee == null)
            {
                Response.StatusCode = 404;
                return View("EmployeeNotFound", id);
            }

            return RedirectToAction("Index");
        }

        public ActionResult About()
        {
            return View();
        }

        public ActionResult ContactUs()
        {
            return View();
        }
    }
}
