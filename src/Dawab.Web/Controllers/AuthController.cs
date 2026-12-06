using Dawab.Application.Common.Interfaces;
using Dawab.Application.DTOs.Auth;
using Dawab.Domain.Enums;
using Dawab.Web.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace Dawab.Web.Controllers;

public class AuthController : Controller
{
    private const string GoogleRegistrationEmailKey = "GoogleRegistration:Email";
    private const string GoogleRegistrationNameKey = "GoogleRegistration:Name";
    private const string GoogleRegistrationPictureKey = "GoogleRegistration:Picture";

    private readonly IAuthService _authService;
    private readonly IAuthenticationSchemeProvider _schemeProvider;

    public AuthController(IAuthService authService, IAuthenticationSchemeProvider schemeProvider)
    {
        _authService = authService;
        _schemeProvider = schemeProvider;
    }

    [HttpGet]
    public IActionResult Login()
    {
        return View(new LoginViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _authService.LoginAsync(new LoginDto
        {
            Phone = model.Phone,
            Password = model.Password
        });

        if (result == null)
        {
            ModelState.AddModelError(string.Empty, "رقم الهاتف أو كلمة المرور غير صحيحة.");
            return View(model);
        }

        HttpContext.Session.SetString("UserId", result.UserId.ToString());
        HttpContext.Session.SetString("UserName", result.Name);
        HttpContext.Session.SetString("UserRole", result.Role.ToString());

        TempData["SuccessMessage"] = $"مرحباً بعودتك يا {result.Name}!";
        return RedirectToRoleDashboard(result.Role);
    }

    [HttpGet]
    public IActionResult GoogleLogin()
    {
        var scheme = _schemeProvider.GetSchemeAsync("Google").GetAwaiter().GetResult();
        if (scheme == null)
        {
            TempData["ErrorMessage"] = "تسجيل الدخول عبر Google غير مفعل حتى إعداد مفاتيح الخدمة.";
            return RedirectToAction(nameof(Login));
        }

        return Challenge(new AuthenticationProperties
        {
            RedirectUri = Url.Action(nameof(GoogleCallback))
        }, "Google");
    }

    [HttpGet]
    public async Task<IActionResult> GoogleCallback()
    {
        var result = await HttpContext.AuthenticateAsync("GoogleCookie");
        if (!result.Succeeded)
        {
            TempData["ErrorMessage"] = "تعذر التحقق من حساب Google.";
            return RedirectToAction(nameof(Login));
        }

        var email = result.Principal?.FindFirstValue(ClaimTypes.Email);
        var name = result.Principal?.FindFirstValue(ClaimTypes.Name) ?? "مستخدم Google";
        var picture = result.Principal?.FindFirst("picture")?.Value;
        if (string.IsNullOrWhiteSpace(email))
        {
            await HttpContext.SignOutAsync("GoogleCookie");
            TempData["ErrorMessage"] = "تعذر الحصول على البريد الإلكتروني من حساب Google.";
            return RedirectToAction(nameof(Login));
        }

        var auth = await _authService.LoginWithGoogleAsync(email, name, picture);
        if (auth == null)
        {
            HttpContext.Session.Remove(GoogleRegistrationPictureKey);
            HttpContext.Session.SetString(GoogleRegistrationEmailKey, email);
            HttpContext.Session.SetString(GoogleRegistrationNameKey, name);
            if (!string.IsNullOrWhiteSpace(picture))
            {
                HttpContext.Session.SetString(GoogleRegistrationPictureKey, picture);
            }

            await HttpContext.SignOutAsync("GoogleCookie");
            return RedirectToAction(nameof(GoogleRegister));
        }

        await HttpContext.SignOutAsync("GoogleCookie");
        HttpContext.Session.SetString("UserId", auth.UserId.ToString());
        HttpContext.Session.SetString("UserName", auth.Name);
        HttpContext.Session.SetString("UserRole", auth.Role.ToString());
        TempData["SuccessMessage"] = $"مرحباً بعودتك يا {auth.Name}!";
        return RedirectToRoleDashboard(auth.Role);
    }

    [HttpGet]
    public IActionResult GoogleRegister()
    {
        var email = HttpContext.Session.GetString(GoogleRegistrationEmailKey);
        if (string.IsNullOrWhiteSpace(email))
        {
            TempData["ErrorMessage"] = "ابدأ التسجيل باستخدام حساب Google أولاً.";
            return RedirectToAction(nameof(Login));
        }

        return View(new GoogleRegisterViewModel
        {
            Email = email,
            Name = HttpContext.Session.GetString(GoogleRegistrationNameKey) ?? "مستخدم Google"
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GoogleRegister(GoogleRegisterViewModel model)
    {
        var email = HttpContext.Session.GetString(GoogleRegistrationEmailKey);
        if (string.IsNullOrWhiteSpace(email))
        {
            TempData["ErrorMessage"] = "انتهت صلاحية بيانات التسجيل. ابدأ باستخدام Google مرة أخرى.";
            return RedirectToAction(nameof(Login));
        }

        if (model.Role != UserRole.Investor && model.Role != UserRole.Breeder)
        {
            ModelState.AddModelError(nameof(model.Role), "إنشاء حساب متاح للمستثمر أو المربي فقط.");
        }

        if (!ModelState.IsValid)
        {
            model.Email = email;
            model.Name = HttpContext.Session.GetString(GoogleRegistrationNameKey) ?? "مستخدم Google";
            return View(model);
        }

        try
        {
            var auth = await _authService.RegisterWithGoogleAsync(
                email,
                HttpContext.Session.GetString(GoogleRegistrationNameKey) ?? "مستخدم Google",
                model.Phone,
                model.Role,
                HttpContext.Session.GetString(GoogleRegistrationPictureKey));

            HttpContext.Session.Remove(GoogleRegistrationEmailKey);
            HttpContext.Session.Remove(GoogleRegistrationNameKey);
            HttpContext.Session.Remove(GoogleRegistrationPictureKey);
            HttpContext.Session.SetString("UserId", auth.UserId.ToString());
            HttpContext.Session.SetString("UserName", auth.Name);
            HttpContext.Session.SetString("UserRole", auth.Role.ToString());

            TempData["SuccessMessage"] = "تم إنشاء الحساب بنجاح وهو الآن قيد المراجعة والتحقق.";
            return RedirectToRoleDashboard(auth.Role);
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            model.Email = email;
            model.Name = HttpContext.Session.GetString(GoogleRegistrationNameKey) ?? "مستخدم Google";
            return View(model);
        }
    }

    [HttpGet]
    public IActionResult Register(string? role)
    {
        var selectedRole = Enum.TryParse<UserRole>(role, true, out var parsedRole)
            && (parsedRole == UserRole.Investor || parsedRole == UserRole.Breeder)
                ? parsedRole
                : UserRole.Investor;

        return View(new RegisterViewModel { Role = selectedRole });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (model.Role != UserRole.Investor && model.Role != UserRole.Breeder)
        {
            ModelState.AddModelError(nameof(model.Role), "إنشاء حساب متاح للمستثمر أو المربي فقط.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        try
        {
            var result = await _authService.RegisterAsync(new RegisterDto
            {
                Name = model.Name,
                Phone = model.Phone,
                Email = model.Email,
                Password = model.Password,
                Role = model.Role,
                Governorate = model.Governorate,
                FarmName = model.FarmName,
                NationalId = model.NationalId,
                BankName = model.BankName,
                Iban = model.Iban
            });

            HttpContext.Session.SetString("UserId", result.UserId.ToString());
            HttpContext.Session.SetString("UserName", result.Name);
            HttpContext.Session.SetString("UserRole", result.Role.ToString());

            TempData["SuccessMessage"] = "تم إنشاء الحساب بنجاح وهو الآن قيد المراجعة والتحقق.";
            return RedirectToRoleDashboard(result.Role);
        }
        catch (Exception ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(model);
        }
    }

    public IActionResult Logout()
    {
        HttpContext.Session.Clear();
        TempData["SuccessMessage"] = "تم تسجيل الخروج بنجاح.";
        return RedirectToAction("Index", "Home");
    }

    private IActionResult RedirectToRoleDashboard(UserRole role)
    {
        return role switch
        {
            UserRole.Admin => RedirectToAction("Dashboard", "Admin"),
            UserRole.Breeder => RedirectToAction("Dashboard", "Breeder"),
            UserRole.Investor => RedirectToAction("Dashboard", "Investments"),
            _ => RedirectToAction("Index", "Home")
        };
    }
}
