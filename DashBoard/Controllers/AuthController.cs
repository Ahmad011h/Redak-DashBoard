using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Mvc;
using System.Web.Security;
using DashBoard.Models;
using DashBoard.services;
using FirebaseAdmin;
using FirebaseAdmin.Auth;
using Google.Apis.Auth.OAuth2;
using Newtonsoft.Json;
using DashBoard.Filters;

namespace DashBoard.Controllers
{
    [AllowAnonymous]
    [ProviderOnly]
    public class AuthController : BaseController
    {
        private static readonly HttpClient _http = new HttpClient();
        //private readonly FirebaseRtdbService _fb;
        private readonly string _rtdbBase;

        //public AuthController()
        //{
        //    var baseUrl = ConfigurationManager.AppSettings["FirebaseBaseUrl"] ?? "";
        //    _rtdbBase = baseUrl.TrimEnd('/');
        //    _fb = new FirebaseRtdbService(baseUrl,
        //           System.Web.Hosting.HostingEnvironment.MapPath("~/App_Data/firebase-key.json"));

        //    // Ensure Admin SDK is initialized (needed for GetUserByPhoneNumberAsync)
        //    if (FirebaseApp.DefaultInstance == null)
        //    {
        //        var credPath = System.Web.Hosting.HostingEnvironment.MapPath("~/App_Data/firebase-key.json");
        //        FirebaseApp.Create(new AppOptions
        //        {
        //            Credential = GoogleCredential.FromFile(credPath),
        //            ProjectId = ConfigurationManager.AppSettings["FirebaseProjectId"]
        //        });
        //    }
        //}

        // Mirrors App/AccessPins/<uid> shape
        private class AccessPinsDto
        {
            public string AllPin { get; set; }
            public Dictionary<string, string> Estates { get; set; }
        }

        private async Task<bool> HasAnyPinsAsync(string uid)
        {
            var node = await _fb.GetAsync<AccessPinsDto>($"App/AccessPins/{uid}");
            if (node == null) return false;

            if (!string.IsNullOrWhiteSpace(node.AllPin)) return true;
            if (node.Estates != null && node.Estates.Values.Any(v => !string.IsNullOrWhiteSpace(v))) return true;

            return false;
        }
        [HttpGet, AllowAnonymous]
        public ActionResult Login(string returnUrl = null)
        {

            ViewBag.ReturnUrl = returnUrl;
            ViewBag.LoginError = TempData["Login Error"];
            return View(new LoginViewModel());
        }

        [HttpPost, AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Login(LoginViewModel vm, string returnUrl)
        {
            if (!ModelState.IsValid) return View(vm);

            try
            {
                var identifier = (vm.Email ?? "").Trim();   // email OR phone
                var password = (vm.Password ?? "").Trim();

                if (string.IsNullOrEmpty(identifier) || string.IsNullOrEmpty(password))
                {
                    ModelState.AddModelError("", "Please enter your email/phone and password.");
                    return View(vm);
                }

                // Resolve to email if they typed a phone number
                string emailToUse = identifier;
                if (IsE164Phone(identifier))
                {
                    emailToUse = await GetEmailFromAuthByPhoneAsync(identifier)
                                 ?? await GetEmailFromProfileByPhoneAsync(identifier);

                    if (string.IsNullOrEmpty(emailToUse))
                    {
                        ModelState.AddModelError("", "No account found for that phone number.");
                        return View(vm);
                    }
                }

                // Firebase email+password sign-in
                var apiKey = ConfigurationManager.AppSettings["FirebaseApiKey"];
                var url = $"https://identitytoolkit.googleapis.com/v1/accounts:signInWithPassword?key={apiKey}";

                var bodyObj = new { email = emailToUse, password = password, returnSecureToken = true };
                var body = new StringContent(JsonConvert.SerializeObject(bodyObj), Encoding.UTF8, "application/json");

                var resp = await _http.PostAsync(url, body);
                var json = await resp.Content.ReadAsStringAsync();

                if (!resp.IsSuccessStatusCode)
                {
                    dynamic err = JsonConvert.DeserializeObject(json);
                    string msg = err?.error?.message ?? "Login failed.";
                    ModelState.AddModelError("", (msg as string).Replace('_', ' '));
                    return View(vm);
                }

                dynamic data = JsonConvert.DeserializeObject(json);
                string uid = data.localId;
                string email = data.email;
                string idToken = data.idToken;
                Session["idToken"] = idToken;

                // Fetch profile ONCE
                var profile = await _fb.GetAsync<SIGNUP>($"App/User/{uid}") ?? new SIGNUP();
                var typeUser = Convert.ToString(profile.TypeUser).Trim(); // handles int/string

                // Providers only
                if (typeUser != "2")
                {
                    Session.Clear();
                    TempData["loginError"] = "This account is not a provider. Please use the Redak application for users.";
                    return RedirectToAction("Login");
                }

                // OK: mark session
                Session["uid"] = uid;
                Session["isProvider"] = true;
                Session["TypeUser"] = "2";
                Session["profile"] = profile;

                // Optional cookie (if you use FormsAuth)
                FormsAuthentication.SetAuthCookie(email, false);

                // Optional: require profile completion
                if (NeedsProfile(profile))
                    return RedirectToAction("Complete", "Profile");

                // Optional: honor returnUrl if safe
                if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                    return Redirect(returnUrl);

                // Decide landing based on access pins
                var pins = await _fb.GetAsync<DashBoard.Models.AccessPins>($"App/AccessPins/{uid}");
                bool hasPins = pins != null &&
                               (!string.IsNullOrWhiteSpace(pins.AllPin) ||
                                (pins.Estates != null && pins.Estates.Count > 0));

                if (hasPins)
                    return RedirectToAction("Select", "Access"); // show scope picker

                return RedirectToAction("Index", "Home");        // main page
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "Unexpected error: " + ex.Message);
                return View(vm);
            }
        }

        // Simple helper for profile completeness (tweak to your needs)
        private static bool NeedsProfile(SIGNUP p) =>
            p == null ||
            string.IsNullOrWhiteSpace(p.FirstName) ||
            string.IsNullOrWhiteSpace(p.LastName) ||
            string.IsNullOrWhiteSpace(p.Country) ||
            string.IsNullOrWhiteSpace(p.City);

        [HttpPost]
        [ValidateAntiForgeryToken]
        [AllowAnonymous]
        public ActionResult Logout()
        {
            Session.Clear();
            Session.Abandon();
            FormsAuthentication.SignOut();
            return RedirectToAction("Login", "Auth");
        }
    

        // ---------- helpers ----------

        private static bool IsE164Phone(string s) =>
            Regex.IsMatch(s ?? "", @"^\+\d{8,15}$");

        private static string NormalizePhone(string p) =>
            (p ?? "").Trim().Replace(" ", "").Replace("-", "");

        // A) Ask Firebase Auth for the user by phone; return its Email if present
        private async Task<string> GetEmailFromAuthByPhoneAsync(string phone)
        {
            try
            {
                var user = await FirebaseAuth.DefaultInstance.GetUserByPhoneNumberAsync(NormalizePhone(phone));
                if (!string.IsNullOrEmpty(user?.Email)) return user.Email;

                if (!string.IsNullOrEmpty(user?.Uid))
                {
                    var profile = await _fb.GetAsync<SIGNUP>($"App/User/{user.Uid}");
                    return profile?.Email;
                }
            }
            catch (FirebaseAuthException ex) when (ex.AuthErrorCode == AuthErrorCode.UserNotFound)
            {
                // ignore
            }
            return null;
        }

        // B) Fallback: use RTDB (App/User) to map phone -> email
        private async Task<string> GetEmailFromProfileByPhoneAsync(string phone)
        {
            var all = await _fb.GetAsync<Dictionary<string, SIGNUP>>("App/User");
            if (all == null) return null;

            var p = NormalizePhone(phone);
            foreach (var kv in all)
            {
                var v = kv.Value;
                if (v == null) continue;
                var pv = NormalizePhone(v.PhoneNumber);
                if (!string.IsNullOrEmpty(pv) && pv == p)
                    return string.IsNullOrEmpty(v.Email) ? null : v.Email;
            }
            return null;
        }
    }
}
