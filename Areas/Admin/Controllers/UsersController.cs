using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using WebApplication1.Areas.Admin.Models;
using WebApplication1.Data.Entities;

namespace WebApplication1.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class UsersController : Controller
    {
        private readonly UserManager<ManageUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;

        public UsersController(UserManager<ManageUser> userManager, RoleManager<IdentityRole> roleManager)
        {
            _userManager = userManager;
            _roleManager = roleManager;
        }

        public async Task<IActionResult> Index()
        {
            var users = await _userManager.Users.OrderBy(u => u.Email).ToListAsync();
            var model = new List<UserAdminViewModel>();

            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);
                model.Add(new UserAdminViewModel
                {
                    Id = user.Id,
                    UserName = user.UserName,
                    Email = user.Email,
                    PhoneNumber = user.PhoneNumber,
                    DisplayName = user.DisPlayName,
                    BirthDay = user.BirthDay,
                    Address1 = user.Address1,
                    Address2 = user.Address2,
                    BankAccountInfo = user.BankAccountInfo,
                    RewardPoints = user.RewardPoints,
                    CustomerRank = user.CustomerRank,
                    RoleName = roles.FirstOrDefault() ?? user.RoleName,
                    Roles = roles
                });
            }

            return View(model);
        }

        public IActionResult Create()
        {
            PopulateRoles();
            return View(new UserAdminEditViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(UserAdminEditViewModel model)
        {
            if (string.IsNullOrWhiteSpace(model.NewPassword))
            {
                ModelState.AddModelError(nameof(model.NewPassword), "Vui lòng nhập mật khẩu.");
            }

            if (!ModelState.IsValid)
            {
                PopulateRoles(model.RoleName);
                return View(model);
            }

            model.RoleName = string.IsNullOrWhiteSpace(model.RoleName) ? "Customer" : model.RoleName;
            await EnsureRoleAsync(model.RoleName);

            var user = new ManageUser
            {
                UserName = model.UserName,
                Email = model.Email,
                PhoneNumber = model.PhoneNumber,
                DisPlayName = model.DisplayName,
                BirthDay = model.BirthDay,
                Address1 = model.Address1,
                Address2 = model.Address2,
                BankAccountInfo = model.BankAccountInfo,
                RewardPoints = model.RewardPoints,
                CustomerRank = model.CustomerRank,
                RoleName = model.RoleName,
                EmailConfirmed = true
            };

            var result = await _userManager.CreateAsync(user, model.NewPassword);
            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }

                PopulateRoles(model.RoleName);
                return View(model);
            }

            await _userManager.AddToRoleAsync(user, model.RoleName);
            TempData["Success"] = "Đã thêm người dùng thành công.";
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Edit(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            var roles = await _userManager.GetRolesAsync(user);
            var model = new UserAdminEditViewModel
            {
                Id = user.Id,
                UserName = user.UserName,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                DisplayName = user.DisPlayName,
                BirthDay = user.BirthDay == default ? System.DateTime.Today : user.BirthDay,
                Address1 = user.Address1,
                Address2 = user.Address2,
                BankAccountInfo = user.BankAccountInfo,
                RewardPoints = user.RewardPoints,
                CustomerRank = user.CustomerRank,
                RoleName = roles.FirstOrDefault() ?? user.RoleName
            };

            PopulateRoles(model.RoleName);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, UserAdminEditViewModel model)
        {
            id = string.IsNullOrWhiteSpace(id) ? model.Id : id;
            if (string.IsNullOrWhiteSpace(id) || id != model.Id)
            {
                return NotFound();
            }

            if (!ModelState.IsValid)
            {
                PopulateRoles(model.RoleName);
                return View(model);
            }

            model.RoleName = string.IsNullOrWhiteSpace(model.RoleName) ? "Customer" : model.RoleName;
            await EnsureRoleAsync(model.RoleName);

            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            user.UserName = model.UserName;
            user.Email = model.Email;
            user.PhoneNumber = model.PhoneNumber;
            user.DisPlayName = model.DisplayName;
            user.BirthDay = model.BirthDay;
            user.Address1 = model.Address1;
            user.Address2 = model.Address2;
            user.BankAccountInfo = model.BankAccountInfo;
            user.RewardPoints = model.RewardPoints;
            user.CustomerRank = model.CustomerRank;
            user.RoleName = model.RoleName;

            var updateResult = await _userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
            {
                foreach (var error in updateResult.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }

                PopulateRoles(model.RoleName);
                return View(model);
            }

            var currentRoles = await _userManager.GetRolesAsync(user);
            if (currentRoles.Any())
            {
                var removeRolesResult = await _userManager.RemoveFromRolesAsync(user, currentRoles);
                if (!removeRolesResult.Succeeded)
                {
                    AddIdentityErrors(removeRolesResult);
                    PopulateRoles(model.RoleName);
                    return View(model);
                }
            }

            var addRoleResult = await _userManager.AddToRoleAsync(user, model.RoleName);
            if (!addRoleResult.Succeeded)
            {
                AddIdentityErrors(addRoleResult);
                PopulateRoles(model.RoleName);
                return View(model);
            }

            if (!string.IsNullOrWhiteSpace(model.NewPassword))
            {
                var token = await _userManager.GeneratePasswordResetTokenAsync(user);
                var passwordResult = await _userManager.ResetPasswordAsync(user, token, model.NewPassword);
                if (!passwordResult.Succeeded)
                {
                    foreach (var error in passwordResult.Errors)
                    {
                        ModelState.AddModelError(string.Empty, error.Description);
                    }

                    PopulateRoles(model.RoleName);
                    return View(model);
                }
            }

            TempData["Success"] = "Đã cập nhật người dùng thành công.";
            return RedirectToAction(nameof(Index));
        }

        private void PopulateRoles(string selectedRole = null)
        {
            var roles = new[] { "Admin", "Customer", "WarehouseStaff" };
            ViewBag.Roles = roles.Select(r => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem
            {
                Value = r,
                Text = r,
                Selected = r == selectedRole
            }).ToList();
        }

        private async Task EnsureRoleAsync(string roleName)
        {
            if (!string.IsNullOrWhiteSpace(roleName) && !await _roleManager.RoleExistsAsync(roleName))
            {
                await _roleManager.CreateAsync(new IdentityRole(roleName));
            }
        }

        private void AddIdentityErrors(IdentityResult result)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
        }
    }
}
