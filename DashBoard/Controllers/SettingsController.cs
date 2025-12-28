using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Net.Http;
using System.Reflection;           // <-- add this
using System.Text;
using System.Threading.Tasks;
using System.Web.Mvc;
using System.Web.Security;
using DashBoard.Models;
using Newtonsoft.Json;
using DashBoard.Filters;

namespace DashBoard.Controllers
{   
    [Authorize]
    [ProviderOnly]
    public class SettingsController : BaseController
    {
        // GET: /Settings
        [HttpGet]
        public ActionResult Index() => View();

        // ---------- helpers ----------
        private DashBoard.services.FirebaseRtdbService ResolveRtdb()
        {
            var t = typeof(BaseController);

            // private field "_fb"
            var f = t.GetField("_fb", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy);
            if (f != null)
            {
                var v = f.GetValue(this) as DashBoard.services.FirebaseRtdbService;
                if (v != null) return v;
            }

            // try common property names just in case
            foreach (var name in new[] { "Fb", "fb", "Rtdb", "rtdb" })
            {
                var p = t.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy);
                if (p != null)
                {
                    var v = p.GetValue(this) as DashBoard.services.FirebaseRtdbService;
                    if (v != null) return v;
                }
            }
            return null;
        }

        // read a string property by any of several names (case-insensitive)
        private static string GetStringProp(object obj, params string[] names)
        {
            if (obj == null || names == null) return null;
            var t = obj.GetType();

            foreach (var name in names)
            {
                var pi = t.GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                if (pi == null) continue;

                var v = pi.GetValue(obj);
                if (v != null) return v.ToString();
            }
            return null;
        }
        // ---------- /helpers ----------

        // POST: /Settings/DeleteAccount
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<ActionResult> DeleteAccount()
        {
            var uid = Session["uid"] as string;
            if (string.IsNullOrEmpty(uid)) return RedirectToAction("Login", "Auth");

            // get RTDB client safely
            var rtdb = this.Rtdb;
            if (rtdb == null)
            {
                TempData["ok"] = "Could not access the database client.";
                return RedirectToAction("Index");
            }

            // categories you use now
            var cats = new[] { "Restaurant", "Coffee", "Hottel" };

            // collect all of the user's estates (cat, id)
            var myEstates = new List<Tuple<string, string>>();

            foreach (var cat in cats)
            {
                var map = await rtdb.GetAsync<Dictionary<string, Estate>>("App/Estate/" + cat)
                          ?? new Dictionary<string, Estate>();

                foreach (var kv in map.Where(x => x.Value != null &&
                                                  string.Equals(x.Value.IDUser, uid, StringComparison.OrdinalIgnoreCase)))
                {
                    myEstates.Add(Tuple.Create(cat, kv.Key));
                }

                // legacy folder name "hottle" (only if current path is empty)
                if (cat == "Hottel" && map.Count == 0)
                {
                    var legacy = await rtdb.GetAsync<Dictionary<string, Estate>>("App/Estate/hottle")
                                 ?? new Dictionary<string, Estate>();

                    foreach (var kv in legacy.Where(x => x.Value != null &&
                                                         string.Equals(x.Value.IDUser, uid, StringComparison.OrdinalIgnoreCase)))
                    {
                        // push with the actual legacy cat so deletion hits the right path
                        myEstates.Add(Tuple.Create("hottle", kv.Key));
                    }
                }
            }

            var estateIdSet = new HashSet<string>(myEstates.Select(t => t.Item2));

            // delete posts authored by this user OR tied to any of their estates
            var posts = await rtdb.GetAsync<Dictionary<string, Post>>("App/AllPosts")
                        ?? new Dictionary<string, Post>();

            var postIds = posts
                .Where(kv =>
                {
                    var p = kv.Value;
                    if (p == null) return false;

                    // tolerate different property spellings
                    var postUser = GetStringProp(p, "IDUser", "UserId", "UserID", "uid", "UID");
                    var postEstateId = GetStringProp(p, "EstateID", "IDEstate", "EstateId");

                    return string.Equals(postUser, uid, StringComparison.OrdinalIgnoreCase)
                           || (!string.IsNullOrEmpty(postEstateId) && estateIdSet.Contains(postEstateId));
                })
                .Select(kv => kv.Key)
                .ToList();

            foreach (var pid in postIds)
                await rtdb.DeleteAsync("App/AllPosts/" + pid);

            // delete estates (both new and legacy when we queued legacy entries)
            foreach (var t in myEstates)
                await rtdb.DeleteAsync("App/Estate/" + t.Item1 + "/" + t.Item2);

            // delete pins + profile
            await rtdb.DeleteAsync("App/AccessPins/" + uid);
            await rtdb.DeleteAsync("App/User/" + uid);

            // try deleting the Auth account if we have an idToken
            try
            {
                var idToken = Session["idToken"] as string;
                if (!string.IsNullOrWhiteSpace(idToken))
                {
                    var apiKey = ConfigurationManager.AppSettings["FirebaseApiKey"];
                    using (var http = new HttpClient())
                    {
                        var url = $"https://identitytoolkit.googleapis.com/v1/accounts:delete?key={apiKey}";
                        var body = new StringContent(JsonConvert.SerializeObject(new { idToken }),
                                                     Encoding.UTF8, "application/json");
                        await http.PostAsync(url, body);
                    }
                }
            }
            catch { /* ignore */ }

            FormsAuthentication.SignOut();
            Session.Clear();
            TempData["ok"] = "Your account and all data have been deleted.";
            return RedirectToAction("Login", "Auth");
        }
    }
}