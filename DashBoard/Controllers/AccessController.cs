using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Mvc;
using DashBoard.Models;
using DashBoard.services;
using System.Collections.Generic;
using DashBoard.Filters;

namespace DashBoard.Controllers
{
    [Authorize]
    [ProviderOnly]
    public class AccessController : BaseController
    {
        //private readonly FirebaseRtdbService _fb;
        private const string BASE = "App";
        private const string PINBASE = "App/AccessPins";

        //public AccessController()
        //{
        //    var baseUrl = System.Configuration.ConfigurationManager.AppSettings["FirebaseBaseUrl"];
        //    var credPath = System.Web.Hosting.HostingEnvironment.MapPath("~/App_Data/firebase-key.json");
        //    _fb = new FirebaseRtdbService(baseUrl, credPath);
        //}

        private class PinsNode
        {
            public string AllPin { get; set; }
            public Dictionary<string, string> Estates { get; set; }
        }
        // -------- helpers --------
        public class EstateOpt
        {
            public string Id { get; set; }
            public string Cat { get; set; }
            public string Label { get; set; }
            public string Name { get; set; }
        }

        private async Task<List<EstateOpt>> MyEstatesAsync(string uid)
        {
            var cats = new[] { "Restaurant", "Coffee", "Hottel" };
            var estates = new List<EstateOpt>();

            foreach (var cat in cats)
            {
                var map = await _fb.GetAsync<Dictionary<string, Estate>>($"{BASE}/Estate/{cat}")
                          ?? new Dictionary<string, Estate>();
                foreach (var kv in map)
                {
                    var e = kv.Value;
                    if (e?.IDUser == uid)
                    {
                        var name = string.IsNullOrWhiteSpace(e.NameAr) ? e.NameEn : e.NameAr;
                        estates.Add(new EstateOpt
                        {
                            Id = kv.Key,
                            Cat = cat,
                            Name = name,
                            Label = $"{cat} #{kv.Key} — {name}"
                        });
                    }
                }
            }
            // newest first
            estates = estates.OrderByDescending(o => { int n; return int.TryParse(o.Id, out n) ? n : 0; }).ToList();
            return estates;
        }
        // Try several shapes/cases and coerce number->string.
        private (bool IsAll, string Cat, string Id) ReadScope()
        {
            var s = Session["scope"] as string ?? "ALL";
            if (string.Equals(s, "ALL", StringComparison.OrdinalIgnoreCase))
                return (true, null, null);

            var parts = s.Split('|');
            return parts.Length == 2 ? (false, parts[0], parts[1]) : (true, null, null);
        }
        private async Task<string> GetPinAsync(string ownerUid, string cat = null, string id = null)
        {
            object v = null;

            // ALL estates PIN
            if (string.IsNullOrWhiteSpace(cat))
            {
                v = await _fb.GetAsync<object>($"App/EstatePins/{ownerUid}/ALL");
                if (v == null) v = await _fb.GetAsync<object>($"App/EstatePins/{ownerUid}/All");
                return v?.ToString();
            }

            // 1) /{owner}/{Cat}/{id}
            v = await _fb.GetAsync<object>($"App/EstatePins/{ownerUid}/{cat}/{id}");
            if (v != null) return v.ToString();

            // 2) lowercase cat
            var catLower = cat.ToLowerInvariant();
            v = await _fb.GetAsync<object>($"App/EstatePins/{ownerUid}/{catLower}/{id}");
            if (v != null) return v.ToString();

            // 3) /{owner}/{Cat}/{id}/pin
            v = await _fb.GetAsync<object>($"App/EstatePins/{ownerUid}/{cat}/{id}/pin");
            if (v != null) return v.ToString();

            // 4) /{owner}/{cat-lower}/{id}/pin
            v = await _fb.GetAsync<object>($"App/EstatePins/{ownerUid}/{catLower}/{id}/pin");
            if (v != null) return v.ToString();

            // 5) flat key: /{owner}/{Cat|id}
            var flatKey = $"{cat}|{id}";
            v = await _fb.GetAsync<object>($"App/EstatePins/{ownerUid}/{flatKey}");
            if (v != null) return v.ToString();

            // Not found
            return null;
        }
        // -------- Select scope (modal-like) --------
        [HttpGet, Authorize]
        public async Task<ActionResult> Select()
        {
            var uid = Session["uid"] as string;
            if (string.IsNullOrEmpty(uid)) return RedirectToAction("Login", "Auth");

            var pins = await _fb.GetAsync<DashBoard.Models.AccessPins>($"App/AccessPins/{uid}");
            bool hasPins = pins != null &&
                           (!string.IsNullOrWhiteSpace(pins.AllPin) ||
                            (pins.Estates != null && pins.Estates.Count > 0));
            if (!hasPins) return RedirectToAction("Index", "Home"); // skip the picker

            ViewBag.MyEstates = await MyEstatesAsync(uid);
            ViewBag.ActiveScope = (Session["scopeType"] as string) ?? "";
            return View();  // IMPORTANT: no Content()/Json() here
        }
        [Authorize]
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<ActionResult> Select(string scope, string pin)
        {
            var uid = Session["uid"] as string;
            if (string.IsNullOrEmpty(uid)) return RedirectToAction("Login", "Auth");

            scope = string.IsNullOrWhiteSpace(scope) ? (Request.Form["scope"] ?? "") : scope;
            pin = string.IsNullOrWhiteSpace(pin) ? (Request.Form["pin"] ?? "") : pin;

            if (string.IsNullOrWhiteSpace(scope) || string.IsNullOrWhiteSpace(pin))
            {
                TempData["ok"] = "Please choose a target and enter the PIN.";
                return RedirectToAction("Select");
            }
            pin = pin.Trim();

            string expected = null;

            if (string.Equals(scope, "ALL", StringComparison.OrdinalIgnoreCase))
            {
                // "All estates" is owned by the current account
                expected = await GetAllPinAsync(uid);
            }
            else
            {
                // scope looks like: "Restaurant|318"
                var parts = scope.Split('|');
                if (parts.Length != 2)
                {
                    TempData["ok"] = "Invalid selection.";
                    return RedirectToAction("Select");
                }
                var cat = parts[0];
                var id = parts[1];

                // find estate owner
                var estate = await _fb.GetAsync<Estate>($"App/Estate/{cat}/{id}");
                var ownerUid = estate?.IDUser;

                if (string.IsNullOrEmpty(ownerUid))
                {
                    TempData["ok"] = "Estate not found.";
                    return RedirectToAction("Select");
                }

                // Pins are under App/AccessPins/<OWNER_UID>/Estates/<EstateID>
                expected = await GetEstatePinAsync(ownerUid, id);

                // Optional fallback (if you ever saved pins under your own uid):
                if (string.IsNullOrEmpty(expected))
                    expected = await GetEstatePinAsync(uid, id);
            }

            if (string.IsNullOrEmpty(expected))
            {
                TempData["ok"] = "No PIN set by the owner.";
                return RedirectToAction("Select");
            }

            if (!string.Equals(expected, pin, StringComparison.Ordinal))
            {
                TempData["ok"] = "Wrong PIN.";
                return RedirectToAction("Select");
            }

            // success
            Session["scope"] = scope; // "ALL" or "Category|EstateID"
            TempData["ok"] = "Access granted.";
            return RedirectToAction("Index", "Estates");
        }
        // Reads value as object then ToString(), so it works for "123" or 123
        private async Task<string> GetAllPinAsync(string ownerUid)
        {
            var v = await _fb.GetAsync<object>($"App/AccessPins/{ownerUid}/AllPin");
            return v?.ToString();
        }

        private async Task<string> GetEstatePinAsync(string ownerUid, string estateId)
        {
            var v = await _fb.GetAsync<object>($"App/AccessPins/{ownerUid}/Estates/{estateId}");
            return v?.ToString();
        }

        // -------- Manage PINs (owner) --------
        [HttpGet]
        public async Task<ActionResult> ManagePins()
        {
            var uid = Session["uid"] as string;
            if (string.IsNullOrEmpty(uid)) return RedirectToAction("Login", "Auth");

            var estates = await MyEstatesAsync(uid);
            var allPin = await _fb.GetAsync<string>($"{PINBASE}/{uid}/AllPin") ?? "";
            var pins = await _fb.GetAsync<Dictionary<string, string>>($"{PINBASE}/{uid}/Estates")
                       ?? new Dictionary<string, string>();

            ViewBag.AllPin = allPin;
            ViewBag.MyEstates = estates;
            ViewBag.Pins = pins; // key = EstateID, value = PIN
            return View();
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<ActionResult> ManagePins(string AllPin)
        {
            var uid = Session["uid"] as string;
            if (string.IsNullOrEmpty(uid)) return RedirectToAction("Login", "Auth");

            // save AllPin
            await _fb.PutAsync($"{PINBASE}/{uid}/AllPin", AllPin ?? "");

            // collect per-estate pins from form: fields named pin_<EstateID>
            var estates = await MyEstatesAsync(uid);
            foreach (var e in estates)
            {
                var key = $"pin_{e.Id}";
                var val = Request.Form[key] ?? "";
                await _fb.PutAsync($"{PINBASE}/{uid}/Estates/{e.Id}", val);
            }

            TempData["ok"] = "PINs saved.";
            return RedirectToAction("ManagePins");
        }

        // optional: quick clear / change
        [HttpPost]
        public ActionResult ClearScope()
        {
            Session["scopeType"] = null;
            Session["scopeEstateId"] = null;
            Session["scopeEstateCat"] = null;
            TempData["ok"] = "Scope cleared.";
            return RedirectToAction("Select");
        }
    }
}