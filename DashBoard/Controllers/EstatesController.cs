using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;
using DashBoard.Models;
using DashBoard.services;
using Google.Apis.Auth.OAuth2;
using Google.Cloud.Storage.V1;
using System.Text.RegularExpressions;

// NEW:
using System.Net.Http;
using System.Text;
using Newtonsoft.Json;
using DashBoard.Filters;

namespace DashBoard.Controllers
{
    [Authorize]
    [ProviderOnly]
    public class EstatesController : BaseController
    {
        //private readonly FirebaseRtdbService _fb;
        private const string BASE = "App/Estate";

        private static string BucketName =>
            ConfigurationManager.AppSettings["FirebaseStorageBucket"] ?? "dmbook-db210.appspot.com";

        //public EstatesController()
        //{
        //    var baseUrl = ConfigurationManager.AppSettings["FirebaseBaseUrl"];
        //    var credPath = System.Web.Hosting.HostingEnvironment.MapPath("~/App_Data/firebase-key.json");
        //    _fb = new FirebaseRtdbService(baseUrl, credPath);
        //}

        private async Task<SIGNUP> GetProfileAsync(string uid)
            => await _fb.GetAsync<SIGNUP>($"App/User/{uid}");

        private static string FullName(SIGNUP p)
        {
            var parts = new[] { p?.FirstName, p?.SecondName, p?.LastName };
            var joined = string.Join(" ", parts.Where(s => !string.IsNullOrWhiteSpace(s))).Trim();
            return string.IsNullOrWhiteSpace(joined) ? null : joined;
        }

        private static string CatFromTypeStr(string type)
        {
            switch (type)
            {
                case "1": return "Hottel";
                case "2": return "Coffee";
                case "3": return "Restaurant";
                default: return "Restaurant";
            }
        }

        private static string TypeText(string type)
        {
            switch (type)
            {
                case "1": return "Hottel";
                case "2": return "Coffee";
                case "3": return "Restaurant";
                default: return type ?? "";
            }
        }

        private static Dictionary<string, string[]> MiddleEast() => new Dictionary<string, string[]>
        {
            ["Saudi Arabia"] = new[] { "Riyadh", "Jeddah", "Dammam", "Makkah", "Madinah", "Khobar", "Abha", "Jazan" },
            ["United Arab Emirates"] = new[] { "Dubai", "Abu Dhabi", "Sharjah", "Ajman", "Fujairah", "Ras Al Khaimah" },
            ["Qatar"] = new[] { "Doha", "Al Rayyan", "Al Wakrah" },
            ["Bahrain"] = new[] { "Manama", "Riffa", "Muharraq" },
            ["Kuwait"] = new[] { "Kuwait City", "Hawalli", "Farwaniya" },
            ["Oman"] = new[] { "Muscat", "Salalah", "Sohar" },
            ["Jordan"] = new[] { "Amman", "Irbid", "Zarqa" },
            ["Egypt"] = new[] { "Cairo", "Giza", "Alexandria", "Mansoura" }
        };

        private class IdNode { public int EstateID { get; set; } }

        private StorageClient GetStorage()
        {
            var credPath = System.Web.Hosting.HostingEnvironment.MapPath("~/App_Data/firebase-key.json");
            var credential = GoogleCredential.FromFile(credPath)
                .CreateScoped("https://www.googleapis.com/auth/devstorage.read_write");
            return StorageClient.Create(credential);
        }

        private async Task<string> UploadToStorageAsync(StorageClient storage, string objectName, Stream data, string contentType)
        {
            var token = Guid.NewGuid().ToString();
            var obj = new Google.Apis.Storage.v1.Data.Object
            {
                Bucket = BucketName,
                Name = objectName,
                ContentType = contentType,
                Metadata = new Dictionary<string, string> { { "firebaseStorageDownloadTokens", token } }
            };
            await storage.UploadObjectAsync(obj, data);
            var escaped = Uri.EscapeDataString(objectName);
            return $"https://firebasestorage.googleapis.com/v0/b/{BucketName}/o/{escaped}?alt=media&token={token}";
        }

        private async Task TryDeleteObjectAsync(StorageClient storage, string objectName)
        {
            try { await storage.DeleteObjectAsync(BucketName, objectName); }
            catch { }
        }

        // ---------- NEW: SMS helper (no other behavior changed) ----------
        private static async Task SendUnderProcessSmsAsync(string phone)
        {
            if (string.IsNullOrWhiteSpace(phone)) return;
            try
            {
                var payload = new
                {
                    to = phone.Trim(),
                    message = "شكرا لتعاملكم مع شركة diamondhost لتطبيق رضاك سيتم معالجة طلبك في اقرب وقت ممكن ",
                    sender = "DiamondHost"
                };

                using (var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) })
                using (var content = new StringContent(JsonConvert.SerializeObject(payload), Encoding.UTF8, "application/json"))
                {
                    await client.PostAsync("https://backend-call-center-2.onrender.com/send-sms/underprocess", content);
                }
            }
            catch
            {
                // do not block estate creation if SMS fails
            }
        }

        public async Task<ActionResult> Index()
        {
            var uid = Session["uid"] as string;
            if (string.IsNullOrEmpty(uid)) return RedirectToAction("Login", "Auth");

            var cats = new[] { "Restaurant", "Coffee", "Hottel" };
            var all = new List<Estate>();

            foreach (var cat in cats)
            {
                var map = await _fb.GetAsync<Dictionary<string, Estate>>($"{BASE}/{cat}");
                if (map == null) continue;
                foreach (var kv in map)
                {
                    var e = kv.Value;
                    if (e == null || e.IDUser != uid) continue;
                    e.EstateID = kv.Key;
                    e.Category = cat;
                    all.Add(e);
                }
            }

            all = all.OrderByDescending(e => { int n; return int.TryParse(e.EstateID, out n) ? n : 0; }).ToList();
            var scope = ReadScope();
            if (!scope.IsAll)
            {
                all = all.Where(e =>
                    e != null &&
                    string.Equals(e.Category, scope.Cat, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(e.EstateID, scope.Id, StringComparison.Ordinal)).ToList();
            }
            ViewBag.TypeLabel = new Func<string, string>(TypeText);
            // after you build `all`…
             scope = ReadScope();                 // the helper we added earlier
                                                     // Show the Add button only for the owner (all-estates scope)
            ViewBag.CanAddEstate = scope.IsAll;

            // (optional) if you want owners to still see the button even when scoped
            // to a single estate, use this instead:
            // ViewBag.CanAddEstate = scope.IsAll || scope.IsOwner;
            return View(all);
        }

        [HttpGet]
        public async Task<ActionResult> Details(string cat, string id)
        {
            var uid = Session["uid"] as string;
            if (string.IsNullOrEmpty(uid)) return RedirectToAction("Login", "Auth");
            if (string.IsNullOrWhiteSpace(cat) || string.IsNullOrWhiteSpace(id)) return RedirectToAction("Index");

            var estate = await _fb.GetAsync<Estate>($"{BASE}/{cat}/{id}");
            if (estate == null || estate.IDUser != uid) { TempData["ok"] = "Estate not found."; return RedirectToAction("Index"); }

            estate.Category = cat; estate.EstateID = id;
            ViewBag.TypeText = TypeText(estate.Type);
            return View(estate);
        }

        [HttpGet]
        public async Task<ActionResult> Create()
        {
            var uid = Session["uid"] as string;
            if (string.IsNullOrEmpty(uid)) return RedirectToAction("Login", "Auth");

            var profile = await GetProfileAsync(uid);
            ViewBag.OwnerName = FullName(profile) ?? "";
            ViewBag.CC = MiddleEast();
            ViewBag.Countries = MiddleEast().Keys.ToList();
            ViewBag.DefaultCtry = MiddleEast().Keys.First();
            ViewBag.Bucket = BucketName;
            ViewBag.RestaurantTypes = CuisineOptions.All;   // for type picker

            return View();
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<ActionResult> Create(
           string Type,
           string NameAr, string NameEn,
           string BranchAr, string BranchEn,
           string Country, string City, string State,
           string Entry, string Sessions,
           string OwnerName,
           string EstatePhoneNumber,
           string MenuLink,
           double? Lat, double? Lon,
           string IsThereBreakfastLounge, string BreakfastLoungePrice,
           string IsThereLaunchLounge, string LaunchLoungePrice,
           string IsThereDinnerLounge, string DinnerLoungePrice,
           string HasKidsArea, string HasValet, string ValetWithFees,
           string IsSmokingAllowed, string Music,
           string TypeofRestaurant,
           string BioAr = null, string BioEn = null,
           string additionals = null, string roomServices = null,
           IEnumerable<HttpPostedFileBase> PhotoFiles = null,
           HttpPostedFileBase FacilityPdf = null,
           HttpPostedFileBase TaxPdf = null
       )
        {
            ModelState.Remove("EstatePhoneNumber");

            var uid = Session["uid"] as string;
            if (string.IsNullOrEmpty(uid)) return RedirectToAction("Login", "Auth");

            if (string.IsNullOrWhiteSpace(NameAr) && string.IsNullOrWhiteSpace(NameEn))
            { TempData["ok"] = "Name is required (Arabic or English)."; return RedirectToAction("Create"); }
            if (string.IsNullOrWhiteSpace(BranchAr) || string.IsNullOrWhiteSpace(BranchEn))
            { TempData["ok"] = "Branch (Arabic & English) is required."; return RedirectToAction("Create"); }

            // Ensure owner name (from profile if not supplied)
            SIGNUP profileForSms = null;
            if (string.IsNullOrWhiteSpace(OwnerName))
            {
                profileForSms = await _fb.GetAsync<SIGNUP>($"App/User/{uid}");
                var parts = new[] { profileForSms?.FirstName, profileForSms?.SecondName, profileForSms?.LastName };
                OwnerName = string.Join(" ", parts.Where(s => !string.IsNullOrWhiteSpace(s))).Trim();
            }
            else
            {
                // still load profile to grab phone for SMS
                profileForSms = await GetProfileAsync(uid);
            }

            if ((Type ?? "") == "3" && string.IsNullOrWhiteSpace(TypeofRestaurant))
            { TempData["ok"] = "Please choose at least one restaurant type."; return RedirectToAction("Create"); }

            // 🔔 SMS on save
            var phoneForSms = profileForSms?.PhoneNumber;
            await SendUnderProcessSmsAsync(phoneForSms);

            var idNode = await _fb.GetAsync<IdNode>("App/EstateID") ?? new IdNode { EstateID = 0 };
            var currentId = idNode.EstateID;
            var estateIdStr = currentId.ToString();

            Func<string, string> Cb = key => string.IsNullOrEmpty(Request[key]) ? "0" : "1";


            // collect multiple checkboxes named "Sessions"
            var sessionsCsv = string.Join(", ",
                (Request.Form.GetValues("Sessions") ?? new string[0])
                    .Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()));

            var estate = new Estate
            {
                IDEstate = estateIdStr,
                IDUser = uid,
                NameAr = NameAr?.Trim(),
                NameEn = NameEn?.Trim(),
                OwnerName = OwnerName?.Trim(),
                BranchAr = BranchAr?.Trim(),
                BranchEn = BranchEn?.Trim(),
                BioAr = BioAr,
                BioEn = BioEn,
                Country = Country?.Trim(),
                City = City?.Trim(),
                State = State?.Trim(),
                Entry = Entry,
                Sessions = sessionsCsv,
                EstatePhoneNumber = string.IsNullOrWhiteSpace(EstatePhoneNumber) ? null : EstatePhoneNumber?.Trim(),
                MenuLink = string.IsNullOrWhiteSpace(MenuLink) ? null : MenuLink?.Trim(),
                Lat = Lat,
                Lon = Lon,
                IsThereBreakfastLounge = Cb("IsThereBreakfastLounge"),
                BreakfastLoungePrice = string.IsNullOrWhiteSpace(BreakfastLoungePrice) ? "0" : BreakfastLoungePrice.Trim(),
                IsThereLaunchLounge = Cb("IsThereLaunchLounge"),
                LaunchLoungePrice = string.IsNullOrWhiteSpace(LaunchLoungePrice) ? "0" : LaunchLoungePrice.Trim(),
                IsThereDinnerLounge = Cb("IsThereDinnerLounge"),
                DinnerLoungePrice = string.IsNullOrWhiteSpace(DinnerLoungePrice) ? "0" : DinnerLoungePrice.Trim(),
                HasKidsArea = Cb("HasKidsArea"),
                HasValet = Cb("HasValet"),
                ValetWithFees = Cb("ValetWithFees"),
                IsSmokingAllowed = Cb("IsSmokingAllowed"),
                Music = Cb("Music"),
                Type = Type?.Trim(),
                TypeofRestaurant = (Type == "3") ? (TypeofRestaurant ?? "").Trim() : null,
                additionals = additionals,
                roomServices = roomServices,
                DateOfRegisteredEstate = DateTime.UtcNow,
                IsAccepted = "1",
                IsCompleted = "1",
                ImageUrls = new List<string>()
            };

            // ---------- HOTEL EXTRAS (Type == "1") ----------
            if (estate.Type == "1")
            {
                // prices
                estate.Price = (Request["Price"] ?? "").Trim();
                estate.PriceLast = (Request["PriceLast"] ?? "").Trim();

                // toggles (reuse the ONE helper defined earlier in the method)
                estate.HasGym = Cb("HasGym");
                estate.HasSwimmingPool = Cb("HasSwimmingPool");
                estate.HasMassage = Cb("HasMassage");
                estate.HasBarber = Cb("HasBarber");
                estate.HasJacuzziInRoom = Cb("HasJacuzziInRoom");

                // --- Rooms + Entry ---
                // Form keys we expect to receive from the Create view
                var formKeys = new[] { "Business", "Double", "Family", "GrandSuite", "Single", "Suite" };

                // How each key should appear in the Entry string
                var labelMap = new Dictionary<string, string>
    {
        { "Business",   "Business Suite" },
        { "Double",     "Double" },
        { "Family",     "Hotel Apartments" },
        { "GrandSuite", "Grand Suite" },
        { "Single",     "Single" },
        { "Suite",      "Suite" }
    };

                var rooms = new Dictionary<string, RoomInfo>();
                var selectedLabels = new List<string>();

                foreach (var rk in formKeys)
                {
                    var rid = (Request[$"Rooms[{rk}].ID"] ?? "").Trim();
                    var rname = (Request[$"Rooms[{rk}].Name"] ?? "").Trim();
                    var rbioAr = (Request[$"Rooms[{rk}].BioAr"] ?? "").Trim();
                    var rbioEn = (Request[$"Rooms[{rk}].BioEn"] ?? "").Trim();
                    var rprice = (Request[$"Rooms[{rk}].Price"] ?? "").Trim();

                    // Consider the room "present" if at least one field is filled
                    bool any = !(string.IsNullOrWhiteSpace(rname) &&
                                 string.IsNullOrWhiteSpace(rbioAr) &&
                                 string.IsNullOrWhiteSpace(rbioEn) &&
                                 string.IsNullOrWhiteSpace(rprice));

                    if (any)
                    {
                        if (string.IsNullOrWhiteSpace(rid))
                            rid = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString();

                        rooms[rk] = new RoomInfo
                        {
                            ID = rid,
                            Name = rname,
                            BioAr = rbioAr,
                            BioEn = rbioEn,
                            Price = rprice
                        };

                        // Collect Entry label
                        if (labelMap.ContainsKey(rk))
                            selectedLabels.Add(labelMap[rk]);
                    }
                }

                estate.Rooms = rooms.Count > 0 ? rooms : null;

                // Overwrite Entry for hotels: the list of room labels the provider filled
                estate.Entry = selectedLabels.Count > 0 ? string.Join(",", selectedLabels) : null;
            }
            // -----------------------------------------------

            var storage = GetStorage();

            if (PhotoFiles != null)
            {
                int nextIdx = 0;
                foreach (var file in PhotoFiles)
                {
                    if (file == null || file.ContentLength <= 0) continue;
                    var ct = file.ContentType ?? "application/octet-stream";
                    if (!ct.StartsWith("image/", StringComparison.OrdinalIgnoreCase)) continue;
                    var ext = Path.GetExtension(file.FileName); if (string.IsNullOrWhiteSpace(ext)) ext = ".jpg";
                    var objectName = $"{estateIdStr}/{nextIdx}{ext}";
                    using (var s = file.InputStream)
                    {
                        var url = await UploadToStorageAsync(storage, objectName, s, ct);
                        estate.ImageUrls.Add(url);
                    }
                    nextIdx++;
                }
                if (estate.ImageUrls.Any())
                    estate.StorageImagesPrefix = $"gs://{BucketName}/{estateIdStr}";
            }

            if (FacilityPdf != null && FacilityPdf.ContentLength > 0)
            {
                var objectName = $"estates/{estateIdStr}/facility_document.pdf";
                using (var s = FacilityPdf.InputStream)
                {
                    estate.FacilityPdfUrl = await UploadToStorageAsync(storage, objectName, s, "application/pdf");
                }
                estate.FacilityPdfStoragePath = $"gs://{BucketName}/{objectName}";
            }
            if (TaxPdf != null && TaxPdf.ContentLength > 0)
            {
                var objectName = $"estates/{estateIdStr}/tax_document.pdf";
                using (var s = TaxPdf.InputStream)
                {
                    estate.TaxPdfUrl = await UploadToStorageAsync(storage, objectName, s, "application/pdf");
                }
                estate.TaxPdfStoragePath = $"gs://{BucketName}/{objectName}";
            }
            var cat = CatFromTypeStr(Type);
            await _fb.PutAsync($"App/Estate/{cat}/{estateIdStr}", estate);
            await _fb.PutAsync("App/EstateID", new IdNode { EstateID = currentId + 1 });

            TempData["ok"] = $"Estate created (#{estateIdStr}).";
            return RedirectToAction("Details", new { cat = cat, id = estateIdStr });
        }

        [HttpGet]
        public async Task<ActionResult> Edit(string cat, string id)
        {
            var uid = Session["uid"] as string;
            if (string.IsNullOrEmpty(uid)) return RedirectToAction("Login", "Auth");
            if (string.IsNullOrWhiteSpace(cat) || string.IsNullOrWhiteSpace(id)) return RedirectToAction("Index");

            var estate = await _fb.GetAsync<Estate>($"{BASE}/{cat}/{id}");
            if (estate == null || estate.IDUser != uid) { TempData["ok"] = "Estate not found."; return RedirectToAction("Index"); }

            estate.Category = cat; estate.EstateID = id;

            ViewBag.CC = MiddleEast();
            ViewBag.Countries = MiddleEast().Keys.ToList();
            ViewBag.DefaultCtry = estate.Country ?? MiddleEast().Keys.First();
            ViewBag.Bucket = BucketName;

            ViewBag.RestaurantTypes = CuisineOptions.All;   // ensure list shows in Edit

            return View(estate);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<ActionResult> Edit(
          string cat, string id,
          string Type,
          string NameAr, string NameEn,
          string BranchAr, string BranchEn,
          string Country, string City, string State,
          string Entry, string Sessions,
          string OwnerName, string EstatePhoneNumber,
          string MenuLink,
          double? Lat, double? Lon,
          string IsThereBreakfastLounge, string BreakfastLoungePrice,
          string IsThereLaunchLounge, string LaunchLoungePrice,
          string IsThereDinnerLounge, string DinnerLoungePrice,
          string HasKidsArea, string HasValet, string ValetWithFees,
          string IsSmokingAllowed, string Music,
          string TypeofRestaurant,
          string BioAr = null, string BioEn = null,
          string additionals = null, string roomServices = null,
          IEnumerable<HttpPostedFileBase> NewPhotos = null
      )
        {
            var uid = Session["uid"] as string;
            if (string.IsNullOrEmpty(uid)) return RedirectToAction("Login", "Auth");

            var path = $"App/Estate/{cat}/{id}";
            var estate = await _fb.GetAsync<Estate>(path);
            if (estate == null || estate.IDUser != uid) return RedirectToAction("Index");

            if ((Type ?? "") == "3" && string.IsNullOrWhiteSpace(TypeofRestaurant))
            {
                TempData["ok"] = "Please choose at least one restaurant type.";
                return RedirectToAction("Edit", new { cat, id });
            }

            // helpers
            Func<string, string> Cb = key => string.IsNullOrEmpty(Request[key]) ? "0" : "1"; var sessionsCsv = string.Join(", ",
                (Request.Form.GetValues("Sessions") ?? new string[0])
                .Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()));

            // basic fields
            estate.Type = Type;
            estate.NameAr = NameAr != null ? NameAr.Trim() : null;
            estate.NameEn = NameEn != null ? NameEn.Trim() : null;
            estate.OwnerName = OwnerName != null ? OwnerName.Trim() : null;
            estate.BranchAr = BranchAr != null ? BranchAr.Trim() : null;
            estate.BranchEn = BranchEn != null ? BranchEn.Trim() : null;
            estate.BioAr = BioAr;
            estate.BioEn = BioEn;
            estate.Country = Country != null ? Country.Trim() : null;
            estate.City = City != null ? City.Trim() : null;
            estate.State = State != null ? State.Trim() : null;
            estate.Entry = Entry;
            estate.Sessions = sessionsCsv;
            estate.EstatePhoneNumber = EstatePhoneNumber != null ? EstatePhoneNumber.Trim() : null;
            estate.MenuLink = MenuLink != null ? MenuLink.Trim() : null;
            estate.Lat = Lat;
            estate.Lon = Lon;

            // toggles + prices
            estate.IsThereBreakfastLounge = Cb("IsThereBreakfastLounge");
            estate.BreakfastLoungePrice = string.IsNullOrWhiteSpace(BreakfastLoungePrice) ? "0" : BreakfastLoungePrice.Trim();
            estate.IsThereLaunchLounge = Cb("IsThereLaunchLounge");
            estate.LaunchLoungePrice = string.IsNullOrWhiteSpace(LaunchLoungePrice) ? "0" : LaunchLoungePrice.Trim();
            estate.IsThereDinnerLounge = Cb("IsThereDinnerLounge");
            estate.DinnerLoungePrice = string.IsNullOrWhiteSpace(DinnerLoungePrice) ? "0" : DinnerLoungePrice.Trim();

            estate.HasKidsArea = Cb("HasKidsArea");
            estate.HasValet = Cb("HasValet");
            estate.ValetWithFees = Cb("ValetWithFees");
            estate.IsSmokingAllowed = Cb("IsSmokingAllowed");
            estate.Music = Cb("Music");

            estate.TypeofRestaurant = (Type == "3") ? ((TypeofRestaurant ?? "").Trim()) : null;
            estate.additionals = additionals;
            estate.roomServices = roomServices;

            // -------- Hotel-only extras (Type == "1") --------
            // -------- Hotel-only extras (Type == "1") --------
            if (Type == "1")
            {
                // prices (leave as-is if you also edit Price/PriceLast here)
                estate.Price = (Request["Price"] ?? "").Trim();
                estate.PriceLast = (Request["PriceLast"] ?? "").Trim();

                // toggles (reuse the ONE helper defined once at the top of the action)
                estate.HasGym = Cb("HasGym");
                estate.HasSwimmingPool = Cb("HasSwimmingPool");
                estate.HasMassage = Cb("HasMassage");
                estate.HasBarber = Cb("HasBarber");
                estate.HasJacuzziInRoom = Cb("HasJacuzziInRoom");

                // --- Rooms + Entry ---
                var formKeys = new[] { "Business", "Double", "Family", "GrandSuite", "Single", "Suite" };
                var labelMap = new Dictionary<string, string>
    {
        { "Business",   "Business Suite" },
        { "Double",     "Double" },
        { "Family",     "Hotel Apartments" },
        { "GrandSuite", "Grand Suite" },
        { "Single",     "Single" },
        { "Suite",      "Suite" }
    };

                var rooms = new Dictionary<string, RoomInfo>();
                var selectedLabels = new List<string>();

                foreach (var rk in formKeys)
                {
                    var rid = (Request[$"Rooms[{rk}].ID"] ?? "").Trim();
                    var rname = (Request[$"Rooms[{rk}].Name"] ?? "").Trim();
                    var rbioAr = (Request[$"Rooms[{rk}].BioAr"] ?? "").Trim();
                    var rbioEn = (Request[$"Rooms[{rk}].BioEn"] ?? "").Trim();
                    var rprice = (Request[$"Rooms[{rk}].Price"] ?? "").Trim();

                    bool any = !(string.IsNullOrWhiteSpace(rname) &&
                                 string.IsNullOrWhiteSpace(rbioAr) &&
                                 string.IsNullOrWhiteSpace(rbioEn) &&
                                 string.IsNullOrWhiteSpace(rprice));

                    if (any)
                    {
                        if (string.IsNullOrWhiteSpace(rid))
                            rid = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString();

                        rooms[rk] = new RoomInfo
                        {
                            ID = rid,
                            Name = rname,
                            BioAr = rbioAr,
                            BioEn = rbioEn,
                            Price = rprice
                        };

                        if (labelMap.ContainsKey(rk))
                            selectedLabels.Add(labelMap[rk]);
                    }
                }

                estate.Rooms = rooms.Count > 0 ? rooms : null;

                // Overwrite Entry for hotels on edit
                estate.Entry = selectedLabels.Count > 0 ? string.Join(",", selectedLabels) : null;
            }
            else
            {
                // Not a hotel: keep non-hotel fields clean
                estate.Rooms = null;
                estate.Fasilty = null;
                // estate.Entry stays whatever you post from the non-hotel UI
            }

            // images (append)
            if (NewPhotos != null)
            {
                var storage = GetStorage();
                int nextIdx = (estate.ImageUrls != null) ? estate.ImageUrls.Count : 0;
                if (estate.ImageUrls == null) estate.ImageUrls = new List<string>();

                foreach (var file in NewPhotos)
                {
                    if (file == null || file.ContentLength <= 0) continue;
                    var ct = file.ContentType ?? "application/octet-stream";
                    if (!ct.StartsWith("image/", StringComparison.OrdinalIgnoreCase)) continue;

                    var ext = Path.GetExtension(file.FileName);
                    if (string.IsNullOrWhiteSpace(ext)) ext = ".jpg";

                    var objectName = id + "/" + nextIdx + ext;
                    using (var s = file.InputStream)
                    {
                        var url = await UploadToStorageAsync(storage, objectName, s, ct);
                        estate.ImageUrls.Add(url);
                    }
                    nextIdx++;
                }

                if (estate.ImageUrls.Any())
                    estate.StorageImagesPrefix = "gs://" + BucketName + "/" + id;
            }

            await _fb.PutAsync(path, estate);
            return RedirectToAction("Details", new { cat, id });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<ActionResult> DeleteImage(string cat, string id, int index)
        {
            var uid = Session["uid"] as string;
            if (string.IsNullOrEmpty(uid)) return RedirectToAction("Login", "Auth");

            var estate = await _fb.GetAsync<Estate>($"{BASE}/{cat}/{id}");
            if (estate == null || estate.IDUser != uid) return RedirectToAction("Index");

            if (estate.ImageUrls == null || index < 0 || index >= estate.ImageUrls.Count)
                return RedirectToAction("Edit", new { cat, id });

            var storage = GetStorage();
            foreach (var ext in new[] { ".jpg", ".jpeg", ".png", ".webp" })
                await TryDeleteObjectAsync(storage, $"{id}/{index}{ext}");

            estate.ImageUrls.RemoveAt(index);
            await _fb.PutAsync<Estate>($"{BASE}/{cat}/{id}", estate);
            TempData["ok"] = "Image removed.";
            return RedirectToAction("Edit", new { cat, id });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<ActionResult> Delete(string cat, string id)
        {
            var uid = Session["uid"] as string;
            if (string.IsNullOrEmpty(uid)) return RedirectToAction("Login", "Auth");

            var estate = await _fb.GetAsync<Estate>($"{BASE}/{cat}/{id}");
            if (estate == null || estate.IDUser != uid) { TempData["ok"] = "Not found."; return RedirectToAction("Index"); }

            var storage = GetStorage();

            if (estate.ImageUrls != null)
            {
                for (int i = 0; i < Math.Max(estate.ImageUrls.Count, 50); i++)
                    foreach (var ext in new[] { ".jpg", ".jpeg", ".png", ".webp" })
                        await TryDeleteObjectAsync(storage, $"{id}/{i}{ext}");
            }

            await TryDeleteObjectAsync(storage, $"estates/{id}/facility_document.pdf");
            await TryDeleteObjectAsync(storage, $"estates/{id}/tax_document.pdf");

            try { await _fb.DeleteAsync($"{BASE}/{cat}/{id}"); } catch { }
            TempData["ok"] = "Estate deleted.";
            return RedirectToAction("Index");
        }
    }

    internal static class CuisineOptions
    {
        public static readonly object[] All = new object[]
        {
        new { en="Popular restaurant", ar="مطعم شعبي" },
        new { en="Indian Restaurant", ar="مطعم هندي" },
        new { en="Italian", ar="إيطالي" },
        new { en="Seafood Restaurant", ar="مطعم مأكولات بحرية" },
        new { en="Fast Food", ar="وجبات سريعة" },
        new { en="Steak", ar="ستيك" },
        new { en="Grills", ar="مشاوي" },
        new { en="Healthy", ar="صحي" },
        new { en="Albanian cuisine", ar="المطبخ الألباني" },
        new { en="Argentinian cuisine", ar="المطبخ الأرجنتيني" },
        new { en="American cuisine", ar="المطبخ الأمريكي" },
        new { en="Anglo Indian cuisine", ar="المطبخ الأنجل-هندي" },
        new { en="Arabic cuisine", ar="المطبخ العربي" },
        new { en="Armenian cuisine", ar="المطبخ الأرمني" },
        new { en="Assyrian/Syriac cuisine", ar="المطبخ الآشوري/السرياني" },
        new { en="Azerbaijani cuisine", ar="المطبخ الأذربيجاني" },
        new { en="Bangladeshi cuisine", ar="المطبخ البنغلاديشي" },
        new { en="Bengali cuisine", ar="المطبخ البنغالي" },
        new { en="Berber cuisine", ar="المطبخ الأمازيغي" },
        new { en="Brazilian cuisine", ar="المطبخ البرازيلي" },
        new { en="British cuisine", ar="المطبخ البريطاني" },
        new { en="Bulgarian cuisine", ar="المطبخ البلغاري" },
        new { en="Cajun cuisine", ar="المطبخ الكاجون" },
        new { en="Cantonese cuisine", ar="المطبخ الكانتوني" },
        new { en="Caribbean cuisine", ar="المطبخ الكاريبي" },
        new { en="Chechen cuisine", ar="المطبخ الشيشاني" },
        new { en="Chinese cuisine", ar="المطبخ صيني" },
        new { en="Chinese Islam cuisine", ar="المطبخ الصيني الإسلامي" },
        new { en="Circassian cuisine", ar="المطبخ الشركسي" },
        new { en="Cypriot cuisine", ar="المطبخ قبرصي" },
        new { en="Czech cuisine", ar="المطبخ التشيكي" },
        new { en="Danish cuisine", ar="المطبخ الدنماركي" },
        new { en="Egyptian cuisine", ar="المطبخ المصري" },
        new { en="English cuisine", ar="المطبخ الإنجليزي" },
        new { en="Ethiopian cuisine", ar="المطبخ الإثيوبي" },
        new { en="Eritrean cuisine", ar="المطبخ الإريتري" },
        new { en="French cuisine", ar="المطبخ الفرنسي" },
        new { en="Filipino cuisine", ar="المطبخ الفلبيني" },
        new { en="Georgian cuisine", ar="المطبخ الجورجي" },
        new { en="German cuisine", ar="المطبخ الألماني" },
        new { en="Greek cuisine", ar="المطبخ اليوناني" },
        new { en="Hyderabad cuisine", ar="المطبخ الحيدر أباد" },
        new { en="Indian cuisine", ar="المطبخ الهندي" },
        new { en="Indian Chinese cuisine", ar="المطبخ الهندي الصيني" },
        new { en="Indian Singaporean cuisine", ar="المطبخ الهندي السنغافوري" },
        new { en="Indonesian cuisine", ar="المطبخ الإندونيسي" },
        new { en="Irish cuisine", ar="المطبخ الأيرلندي" },
        new { en="Italian-American cuisine", ar="المطبخ الإيطالي الأمريكي" },
        new { en="Jamaican cuisine", ar="المطبخ الجامايكي" },
        new { en="Japanese cuisine", ar="المطبخ الياباني" },
        new { en="Kazakh cuisine", ar="المطبخ الكازاخستاني" },
        new { en="Korean cuisine", ar="المطبخ الكوري" },
        new { en="Kurdish cuisine", ar="المطبخ الكردي" },
        new { en="Lebanese cuisine", ar="المطبخ اللبناني" },
        new { en="Malaysian cuisine", ar="المطبخ الماليزي" },
        new { en="Malaysian Chinese cuisine", ar="المطبخ الماليزي الصيني" },
        new { en="Malaysian Indian cuisine", ar="المطبخ الماليزي الهندي" },
        new { en="Mexican cuisine", ar="المطبخ المكسيكي" },
        new { en="Mughal cuisine", ar="المطبخ المغولي" },
        new { en="Indigenous Cuisine of the Americas", ar="مطبخ السكان الأصليين في الأمريكتين" },
        new { en="New Mexico cuisine", ar="مطبخ نيو مكسيكو" },
        new { en="Pashto cuisine", ar="المطبخ البشتوني" },
        new { en="Pakistani cuisine", ar="المطبخ الباكستاني" },
        new { en="Iranian cuisine", ar="المطبخ الإيراني" },
        new { en="Peruvian cuisine", ar="المطبخ البيروفي" },
        new { en="Portuguese cuisine", ar="مطبخ برتغالي" },
        new { en="Punjabi cuisine", ar="المطبخ البنجابي" },
        new { en="Serbian cuisine", ar="مطبخ صربي" },
        new { en="Slovak cuisine", ar="مطبخ سلوفاكي" },
        new { en="Somali cuisine", ar="مطبخ صومالي" },
        new { en="Spanish cuisine", ar="مطبخ أسباني" },
        new { en="Sri Lankan cuisine", ar="مطبخ سريلانكي" },
        new { en="Taiwanese cuisine", ar="مطبخ تايواني" },
        new { en="Texas cuisine", ar="مطبخ تكساس" },
        new { en="Turkish cuisine", ar="مطبخ تركي" },
        new { en="Ukrainian cuisine", ar="مطبخ أوكراني" },
        new { en="Vietnamese cuisine", ar="مطبخ فيتنامي" },
        new { en="Zambian cuisine", ar="مطبخ زامبيا" },
        new { en="Roman cuisine", ar="مطبخ روماني" },
        new { en="Romanian cuisine", ar="مطبخ رومانيا" },
        new { en="Russian cuisine", ar="مطبخ روسي" },
        new { en="Moroccan cuisine", ar="مطبخ مغربي" },
        new { en="Tunisian cuisine", ar="مطبخ تونسي" },
        new { en="Bahraini cuisine", ar="مطبخ بحريني" },
        new { en="Kuwaiti cuisine", ar="مطبخ كويتي" },
        new { en="Emirati cuisine", ar="المطبخ الإماراتي" },
        new { en="Algerian cuisine", ar="مطبخ جزائري" },
        new { en="Sudanese cuisine", ar="مطبخ سوداني" },
        new { en="Jordanian cuisine", ar="مطبخ أردني" },
        new { en="Syrian cuisine", ar="مطبخ سوري" },
        new { en="Palestinian cuisine", ar="مطبخ فلسطيني" },
        new { en="Iraqi cuisine", ar="مطبخ عراقي" }
        };
    }
}