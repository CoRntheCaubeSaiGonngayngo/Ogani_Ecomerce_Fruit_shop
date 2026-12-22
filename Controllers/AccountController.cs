using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;
using System.Security.Claims;
using System.Linq;
using System.Collections.Generic;
using WebApplication1.Data;
using WebApplication1.Data.Entities;
using WebApplication1.Models;

namespace WebApplication1.Controllers
{
    [AllowAnonymous]
    public class AccountController : Controller
    {
        private const string AppCookieScheme = "OganiAuth";
        private readonly SignInManager<ManageUser> _signInManager;
        private readonly UserManager<ManageUser> _userManager;
        private readonly ManageAppDbContext _context;

        public AccountController(SignInManager<ManageUser> signInManager, UserManager<ManageUser> userManager, ManageAppDbContext context)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> Login(string returnUrl = "/")
        {
            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
            if (User.Identity?.IsAuthenticated == true)
            {
                var signedInUser = await ResolveCurrentUserAsync(User);
                return LocalRedirect(await ResolveReturnUrlAsync(signedInUser, SanitizeReturnUrl(returnUrl)));
            }

            return View(new LoginViewModel
            {
                ReturnUrl = SanitizeReturnUrl(returnUrl)
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            model.ReturnUrl = SanitizeReturnUrl(model.ReturnUrl);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var loginName = model.EmailOrUserName.Trim();
            var user = await _userManager.FindByEmailAsync(loginName)
                ?? await _userManager.FindByNameAsync(loginName)
                ?? await _context.Users.FirstOrDefaultAsync(u => u.Email == loginName || u.UserName == loginName);

            if (user == null)
            {
                ModelState.AddModelError(string.Empty, $"Không tìm thấy tài khoản '{loginName}'.");
                return View(model);
            }

            await ClearExternalLoginAsync();
            await PrepareUserForLoginAsync(user);

            var isPasswordValid = await _userManager.CheckPasswordAsync(user, model.Password);
            if (isPasswordValid)
            {
                await SignInUserAsync(user, model.RememberMe);
                return RedirectToAction(nameof(LoginDone), new { returnUrl = model.ReturnUrl });
            }

            ModelState.AddModelError(string.Empty, "Mật khẩu không đúng.");
            return View(model);
        }

        [HttpGet]
        public IActionResult Register(string returnUrl = "/")
        {
            return View(new RegisterViewModel
            {
                ReturnUrl = SanitizeReturnUrl(returnUrl)
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            model.ReturnUrl = SanitizeReturnUrl(model.ReturnUrl);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var email = model.Email.Trim();
            var existing = await _userManager.FindByEmailAsync(email);
            if (existing != null)
            {
                ModelState.AddModelError(nameof(model.Email), "Email này đã được sử dụng.");
                return View(model);
            }

            var user = new ManageUser
            {
                UserName = email,
                Email = email,
                DisPlayName = model.DisplayName?.Trim(),
                EmailConfirmed = true,
                RoleName = "Customer",
                CustomerRank = "Thuong"
            };

            var result = await _userManager.CreateAsync(user, model.Password);
            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }

                return View(model);
            }

            await _userManager.AddToRoleAsync(user, "Customer");
            await SignInUserAsync(user, isPersistent: false);
            return RedirectToAction(nameof(LoginDone), new { returnUrl = model.ReturnUrl });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ExternalLogin(string provider, string returnUrl = "/")
        {
            var redirectUrl = Url.Action(nameof(ExternalLoginCallback), "Account", new { returnUrl = SanitizeReturnUrl(returnUrl) });
            var properties = _signInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl);
            return Challenge(properties, provider);
        }

        [HttpGet]
        public async Task<IActionResult> ExternalLoginCallback(string returnUrl = "/", string remoteError = null)
        {
            returnUrl = SanitizeReturnUrl(returnUrl);
            if (!string.IsNullOrWhiteSpace(remoteError))
            {
                TempData["AuthError"] = $"Google trả về lỗi: {remoteError}";
                return RedirectToAction(nameof(Login), new { returnUrl });
            }

            var info = await _signInManager.GetExternalLoginInfoAsync();
            if (info == null)
            {
                TempData["AuthError"] = "Không lấy được thông tin đăng nhập Google.";
                return RedirectToAction(nameof(Login), new { returnUrl });
            }

            var signInResult = await _signInManager.ExternalLoginSignInAsync(info.LoginProvider, info.ProviderKey, isPersistent: false, bypassTwoFactor: true);
            if (signInResult.Succeeded)
            {
                var signedInUser = await _userManager.FindByLoginAsync(info.LoginProvider, info.ProviderKey);
                return LocalRedirect(await ResolveReturnUrlAsync(signedInUser, returnUrl));
            }

            var email = info.Principal.FindFirstValue(ClaimTypes.Email);
            if (string.IsNullOrWhiteSpace(email))
            {
                TempData["AuthError"] = "Tài khoản Google không cung cấp email.";
                return RedirectToAction(nameof(Login), new { returnUrl });
            }

            var user = await _userManager.FindByEmailAsync(email);
            if (user == null)
            {
                user = new ManageUser
                {
                    UserName = email,
                    Email = email,
                    DisPlayName = info.Principal.FindFirstValue(ClaimTypes.Name) ?? email,
                    EmailConfirmed = true,
                    RoleName = "Customer",
                    CustomerRank = "Thuong"
                };

                var createResult = await _userManager.CreateAsync(user);
                if (!createResult.Succeeded)
                {
                    foreach (var error in createResult.Errors)
                    {
                        TempData["AuthError"] = error.Description;
                    }

                    return RedirectToAction(nameof(Login), new { returnUrl });
                }

                await _userManager.AddToRoleAsync(user, "Customer");
            }

            var addLoginResult = await _userManager.AddLoginAsync(user, info);
            if (!addLoginResult.Succeeded && !addLoginResult.Errors.Any(e => e.Code == "LoginAlreadyAssociated"))
            {
                TempData["AuthError"] = addLoginResult.Errors.FirstOrDefault()?.Description ?? "Không thể liên kết tài khoản Google.";
                return RedirectToAction(nameof(Login), new { returnUrl });
            }

            await SignInUserAsync(user, isPersistent: false);
            return RedirectToAction(nameof(LoginDone), new { returnUrl });
        }

        [HttpGet]
        public async Task<IActionResult> LoginDone(string returnUrl = "/")
        {
            var auth = await HttpContext.AuthenticateAsync(AppCookieScheme);
            if (!auth.Succeeded || auth.Principal?.Identity?.IsAuthenticated != true)
            {
                TempData["AuthError"] = $"Đã kiểm tra đúng mật khẩu nhưng request sau chưa đọc được cookie đăng nhập. Cookie hiện có: {string.Join(", ", Request.Cookies.Keys)}";
                return RedirectToAction(nameof(Login), new { returnUrl = SanitizeReturnUrl(returnUrl) });
            }

            var user = await ResolveCurrentUserAsync(auth.Principal);
            if (user == null)
            {
                var claimList = string.Join(", ", auth.Principal.Claims.Select(c => $"{c.Type}={c.Value}"));
                TempData["AuthError"] = $"Cookie đăng nhập đã tồn tại nhưng không tìm thấy user tương ứng. Claims: {claimList}";
                return RedirectToAction(nameof(Login), new { returnUrl = SanitizeReturnUrl(returnUrl) });
            }

            return LocalRedirect(await ResolveReturnUrlAsync(user, SanitizeReturnUrl(returnUrl)));
        }

        [HttpGet]
        public IActionResult AccessDenied()
        {
            return Redirect("/");
        }

        [HttpGet]
        public IActionResult AuthState()
        {
            return Json(new
            {
                isAuthenticated = User.Identity?.IsAuthenticated == true,
                name = User.Identity?.Name,
                cookies = Request.Cookies.Keys
                    .Where(name => name.Contains("Identity") || name.Contains("Ogani") || name.StartsWith("idsrv"))
                    .ToList()
            });
        }

        [HttpGet]
        public async Task<IActionResult> AdminSeedState()
        {
            var user = await _userManager.FindByEmailAsync("admin@admin.com")
                ?? await _context.Users.FirstOrDefaultAsync(u => u.Email == "admin@admin.com" || u.UserName == "admin@admin.com");

            return Json(new
            {
                exists = user != null,
                emailConfirmed = user?.EmailConfirmed,
                userName = user?.UserName,
                email = user?.Email,
                hasPassword = user != null && await _userManager.HasPasswordAsync(user),
                passwordMatchesSeed = user != null && await _userManager.CheckPasswordAsync(user, "Admin@123"),
                roles = user == null ? new string[0] : await _userManager.GetRolesAsync(user)
            });
        }

        [HttpGet]
        public async Task<IActionResult> AccountState(string login)
        {
            if (string.IsNullOrWhiteSpace(login))
            {
                return Json(new { message = "Truyền ?login=email hoặc username để kiểm tra." });
            }

            var user = await _userManager.FindByEmailAsync(login)
                ?? await _userManager.FindByNameAsync(login)
                ?? await _context.Users.FirstOrDefaultAsync(u => u.Email == login || u.UserName == login);

            return Json(new
            {
                exists = user != null,
                id = user?.Id,
                userName = user?.UserName,
                email = user?.Email,
                emailConfirmed = user?.EmailConfirmed,
                hasPassword = user != null && await _userManager.HasPasswordAsync(user),
                roleName = user?.RoleName,
                roles = user == null ? new string[0] : await _userManager.GetRolesAsync(user)
            });
        }

        [HttpGet]
        public async Task<IActionResult> Logout(string returnUrl = "/")
        {
            await SignOutCurrentUserAsync();
            PreventCachedAuthenticatedPage();
            return LocalRedirect(SafeReturnUrl(returnUrl));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> LogoutPost(string returnUrl = "/")
        {
            await SignOutCurrentUserAsync();
            PreventCachedAuthenticatedPage();
            return LocalRedirect(SafeReturnUrl(returnUrl));
        }

        [HttpGet]
        public async Task<IActionResult> ResetCookies()
        {
            await SignOutCurrentUserAsync();
            PreventCachedAuthenticatedPage();
            TempData["AuthError"] = "Đã xóa cookie đăng nhập cũ. Vui lòng đăng nhập lại.";
            return RedirectToAction(nameof(Login));
        }

        private async Task SignOutCurrentUserAsync()
        {
            HttpContext.Session.Clear();
            await _signInManager.SignOutAsync();
            await HttpContext.SignOutAsync(AppCookieScheme);
            await ClearExternalLoginAsync();

            DeleteCookie(".Ogani.Auth");
            DeleteCookie(".Ogani.Identity");
            DeleteCookie(IdentityConstants.ApplicationScheme);
            DeleteCookie(IdentityConstants.ExternalScheme);
            DeleteCookie(IdentityConstants.TwoFactorRememberMeScheme);
            DeleteCookie(IdentityConstants.TwoFactorUserIdScheme);
            DeleteCookie(".AspNetCore.Identity.Application");
            DeleteCookie(".AspNetCore.Identity.External");
            DeleteCookie(".AspNetCore.Identity.TwoFactorRememberMe");
            DeleteCookie(".AspNetCore.Identity.TwoFactorUserId");
            DeleteCookie("idsrv");
            DeleteCookie("idsrv.session");

            foreach (var cookieName in Request.Cookies.Keys.Where(name => name.StartsWith(".AspNetCore.") || name.StartsWith(".Ogani.") || name.StartsWith("Identity.") || name.StartsWith("idsrv")).ToList())
            {
                DeleteCookie(cookieName);
            }
        }

        private async Task ClearExternalLoginAsync()
        {
            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
            await HttpContext.SignOutAsync(IdentityConstants.TwoFactorUserIdScheme);
        }

        private async Task SignInUserAsync(ManageUser user, bool isPersistent)
        {
            await PrepareUserForLoginAsync(user);
            var roles = await _userManager.GetRolesAsync(user);
            var claims = new List<Claim>
            {
                new Claim("sub", user.Id),
                new Claim(ClaimTypes.NameIdentifier, user.Id),
                new Claim(ClaimTypes.Name, user.UserName ?? user.Email ?? user.Id),
                new Claim(ClaimTypes.Email, user.Email ?? string.Empty)
            };

            foreach (var role in roles)
            {
                claims.Add(new Claim(ClaimTypes.Role, role));
            }

            if (!roles.Any() && !string.IsNullOrWhiteSpace(user.RoleName))
            {
                claims.Add(new Claim(ClaimTypes.Role, user.RoleName));
            }

            var identity = new ClaimsIdentity(claims, IdentityConstants.ApplicationScheme);
            var principal = new ClaimsPrincipal(identity);
            var properties = new AuthenticationProperties
            {
                IsPersistent = isPersistent,
                AllowRefresh = true
            };

            await HttpContext.SignInAsync(AppCookieScheme, principal, properties);
        }

        private async Task PrepareUserForLoginAsync(ManageUser user)
        {
            var changed = false;

            if (string.IsNullOrWhiteSpace(user.Email) && !string.IsNullOrWhiteSpace(user.UserName) && user.UserName.Contains("@"))
            {
                user.Email = user.UserName;
                changed = true;
            }

            if (string.IsNullOrWhiteSpace(user.UserName) && !string.IsNullOrWhiteSpace(user.Email))
            {
                user.UserName = user.Email;
                changed = true;
            }

            if (!user.EmailConfirmed)
            {
                user.EmailConfirmed = true;
                changed = true;
            }

            var roles = await _userManager.GetRolesAsync(user);
            if (!roles.Any())
            {
                var targetRole = string.Equals(user.RoleName, "Admin", System.StringComparison.OrdinalIgnoreCase) ? "Admin" : "Customer";
                await EnsureRoleAsync(targetRole);
                await _userManager.AddToRoleAsync(user, targetRole);
                user.RoleName = targetRole;
                changed = true;
            }

            if (string.IsNullOrWhiteSpace(user.RoleName))
            {
                user.RoleName = roles.FirstOrDefault() ?? "Customer";
                changed = true;
            }

            if (changed)
            {
                await _userManager.UpdateAsync(user);
            }
        }

        private async Task EnsureRoleAsync(string roleName)
        {
            var roleStore = HttpContext.RequestServices.GetService(typeof(RoleManager<IdentityRole>)) as RoleManager<IdentityRole>;
            if (roleStore != null && !await roleStore.RoleExistsAsync(roleName))
            {
                await roleStore.CreateAsync(new IdentityRole(roleName));
            }
        }

        private string SafeReturnUrl(string returnUrl)
        {
            return Url.IsLocalUrl(returnUrl) ? returnUrl : Url.Content("~/");
        }

        private string SanitizeReturnUrl(string returnUrl)
        {
            var safeReturnUrl = SafeReturnUrl(returnUrl);
            if (string.IsNullOrWhiteSpace(safeReturnUrl))
            {
                return Url.Content("~/");
            }

            var normalized = safeReturnUrl.TrimEnd('/').ToLowerInvariant();
            if (normalized == "/account/login"
                || normalized == "/account/logindone"
                || normalized == "/account/register"
                || normalized == "/account/resetcookies")
            {
                return Url.Content("~/");
            }

            return safeReturnUrl;
        }

        private async Task<ManageUser> ResolveCurrentUserAsync(ClaimsPrincipal principal)
        {
            var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? principal.FindFirstValue("sub");
            if (!string.IsNullOrWhiteSpace(userId))
            {
                var userById = await _userManager.FindByIdAsync(userId);
                if (userById != null)
                {
                    return userById;
                }
            }

            var userName = principal.Identity?.Name;
            if (!string.IsNullOrWhiteSpace(userName))
            {
                return await _userManager.FindByNameAsync(userName)
                    ?? await _userManager.FindByEmailAsync(userName)
                    ?? await _context.Users.FirstOrDefaultAsync(u => u.UserName == userName || u.Email == userName);
            }

            return null;
        }

        private async Task<string> ResolveReturnUrlAsync(ManageUser user, string returnUrl)
        {
            if (user != null && await _userManager.IsInRoleAsync(user, "Admin") && (string.IsNullOrWhiteSpace(returnUrl) || returnUrl == "/"))
            {
                return "/Admin";
            }

            return SafeReturnUrl(returnUrl);
        }

        private void DeleteCookie(string name)
        {
            Response.Cookies.Delete(name, new CookieOptions { Path = "/" });
        }

        private void PreventCachedAuthenticatedPage()
        {
            Response.Headers[HeaderNames.CacheControl] = "no-store, no-cache, must-revalidate";
            Response.Headers[HeaderNames.Pragma] = "no-cache";
            Response.Headers[HeaderNames.Expires] = "0";
        }
    }
}
