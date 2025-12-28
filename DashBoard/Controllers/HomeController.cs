using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Hosting;
using System.Web.Mvc;
using DashBoard.Models;
using DashBoard.services;
using DashBoard.Filters;

namespace DashBoard.Controllers
{
    [Authorize]
    [ProviderOnly]
    public class HomeController : BaseController
    {
        //private readonly FirebaseRtdbService _fb;
        //public HomeController()
        //{
        //    var baseUrl = ConfigurationManager.AppSettings["FirebaseBaseUrl"];
        //    var dbAuth = ConfigurationManager.AppSettings["FirebaseDbAuth"];   // can be empty
        //    var cred = HostingEnvironment.MapPath("~/App_Data/firebase-key.json");

        //    //_fb = new FirebaseRtdbService(baseUrl.TrimEnd('/'), dbAuth ?? string.Empty, cred);
        //}

        public async Task<ActionResult> Index()
        {
            var uid = Session["uid"] as string;
            if (string.IsNullOrEmpty(uid)) return RedirectToAction("Login", "Auth");

            // Show the user’s estates (or all if you prefer)
            var cats = new[] { "Restaurant", "Coffee", "Hottel" };
            var list = new List<Estate>();

            foreach (var cat in cats)
            {
                var map = await _fb.GetAsync<Dictionary<string, Estate>>($"App/Estate/{cat}")
                          ?? new Dictionary<string, Estate>();
                foreach (var kv in map)
                {
                    var e = kv.Value;
                    if (e?.IDUser == uid)
                    {
                        e.Category = cat;
                        e.EstateID = kv.Key;
                        list.Add(e);
                    }
                }
            }

            var model = list
                .OrderByDescending(e => { int n; return int.TryParse(e.EstateID, out n) ? n : 0; })
                .ToList();

            return View(model);   // <- IMPORTANT
        }
    }
}