using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Hosting;
using System.Web.Mvc;
using DashBoard.services;
using DashBoard.Models;
using System.Web;
using FirebaseAdmin.Auth;
using System;
using System.Web.Security;
using DashBoard.Filters;

namespace DashBoard.Controllers
{
    [ProviderOnly]
    [AllowAnonymous]
    public class SIGNUPController : BaseController
    {
        //private readonly FirebaseRtdbService _fb;
        private const string BasePath = "App/User";

        //public SIGNUPController()
        //{
        //    var baseUrl = System.Configuration.ConfigurationManager.AppSettings["FirebaseBaseUrl"];
        //    var credPath = HostingEnvironment.MapPath("~/App_Data/firebase-key.json");
        //    _fb = new FirebaseRtdbService(baseUrl, credPath);
        //}

        // LIST (admin/debug)
        //public async Task<ActionResult> Index()
        //{
        //    var map = await _fb.GetAsync<Dictionary<string, SIGNUP>>(BasePath);
        //    var list = (map ?? new Dictionary<string, SIGNUP>())
        //               .Select(kv => { kv.Value.Id = kv.Key; return kv.Value; })
        //               .ToList();
        //    return View(list);
        //}

        // GET: /SIGNUP/Create (admin/manual add)
        public ActionResult Create()
        {
            return View(new SIGNUP());
        }

        // POST: /SIGNUP/Create (admin/manual add)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Create(SIGNUP s)
        {
            if (!ModelState.IsValid) return View(s);

            var payload = new SIGNUP
            {
                AcceptedTermsAndConditions = s.AcceptedTermsAndConditions,
                Email = s.Email?.Trim(),
                PhoneNumber = s.PhoneNumber?.Trim(),
                AgentCode = s.AgentCode,
                TypeAccount = s.TypeAccount,
                TypeUser = s.TypeUser,
                // do NOT persist password; model should have [JsonIgnore]
                FirstName = s.FirstName,
                SecondName = s.SecondName,
                LastName = s.LastName,
                Country = s.Country,
                City = s.City,
                Region = s.Region,
                DateOfRegistration = s.DateOfRegistration
            };

            if (!string.IsNullOrWhiteSpace(s.Id))
                await _fb.PutAsync($"{BasePath}/{s.Id}", payload);
            else
                s.Id = await _fb.PostAsync(BasePath, payload);

            return RedirectToAction("Index");
        }

        // --- Add to SIGNUPController (private helpers) ---
        private static readonly (string Name, string Dial)[] _meCountries =
        {
    ("Saudi Arabia", "+966"),
    ("United Arab Emirates", "+971"),
    ("Qatar", "+974"),
    ("Kuwait", "+965"),
    ("Bahrain", "+973"),
    ("Oman", "+968"),
    ("Jordan", "+962"),
    ("Egypt", "+20"),
    ("Lebanon", "+961"),
    ("Iraq", "+964"),
    ("Syria", "+963"),
    ("Yemen", "+967"),
    ("Palestine", "+970")
};

        private static string ToDigits(string s) => new string((s ?? "").Where(char.IsDigit).ToArray());

        /// <summary>
        /// Build E.164 like +9665xxxxxxx. Removes leading trunk '0' from local if present.
        /// </summary>
        private static string BuildE164(string dialCode, string local)
        {
            dialCode = (dialCode ?? "").Trim();
            local = ToDigits(local);

            if (!dialCode.StartsWith("+")) dialCode = "+" + ToDigits(dialCode);
            else dialCode = "+" + ToDigits(dialCode); // normalize like +966

            // Strip a single leading 0 from local part (e.g., SA 055 → 55)
            if (local.StartsWith("0")) local = local.TrimStart('0');

            if (string.IsNullOrEmpty(dialCode) || string.IsNullOrEmpty(local))
                return null;

            // Very light sanity: total length after + should be reasonable (7..15 digits)
            var totalDigits = ToDigits(dialCode) + local;
            if (totalDigits.Length < 7 || totalDigits.Length > 15) return null;

            return dialCode + local;
        }

        [HttpGet, AllowAnonymous]
        public ActionResult REGISTER()
        {
            return View(new SIGNUP());
        }

        [HttpPost, AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> REGISTER(SIGNUP s)
        {
            System.Diagnostics.Debug.WriteLine(">> REGISTER POST reached");

            if (!ModelState.IsValid) return View(s);

            if (!s.AcceptedTermsAndConditions)
            {
                ModelState.AddModelError(nameof(SIGNUP.AcceptedTermsAndConditions), "You Must Accept The Terms");
                return View(s);
            }

            try
            {
                // NEW: read country dial & local number from the form (keeps your model unchanged)
                var dial = Request["PhoneCountry"];   // e.g. +966
                var local = Request["PhoneLocal"];     // e.g. 55123456
                var e164 = BuildE164(dial, local);

                if (string.IsNullOrEmpty(e164))
                {
                    ModelState.AddModelError(nameof(SIGNUP.PhoneNumber),
                        "Please select a country code and enter a valid local number (omit leading 0).");
                    return View(s);
                }

                // 1) Create the Auth user
                var args = new UserRecordArgs
                {
                    Email = s.Email?.Trim(),
                    Password = s.Password,
                    EmailVerified = false,
                    Disabled = false,
                    PhoneNumber = e164                  // <<<<<<<<<<<<<<  set E.164 directly
                };

                var rec = await FirebaseAuth.DefaultInstance.CreateUserAsync(args);
                var uid = rec.Uid;

                // 2) Save profile to RTDB (NO password)
                var profile = new SIGNUP
                {
                    AcceptedTermsAndConditions = s.AcceptedTermsAndConditions,
                    Email = s.Email?.Trim(),
                    PhoneNumber = e164,              // <<<<<<<<<<<<<<  store E.164
                    AgentCode = s.AgentCode,
                    TypeAccount = "3",
                    TypeUser = "2",
                    DateOfRegistration = DateTime.UtcNow
                };

                await _fb.PutAsync("App/User/" + uid, profile);

                // 3) Auto sign-in and redirect to Complete Profile first
                FormsAuthentication.SetAuthCookie(s.Email?.Trim() ?? uid, false);
                Session["uid"] = uid;
                Session["profile"] = profile;

                return RedirectToAction("Complete", "Profile");     // << always complete first
            }
            catch (FirebaseAuthException ex)
            {
                ModelState.AddModelError("", $"Auth error: {ex.Message}");
                return View(s);
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", $"Unexpected error: {ex.Message}");
                return View(s);
            }
        }
    }
}
