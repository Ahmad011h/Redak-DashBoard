using System;
using System.Configuration;
using System.Threading.Tasks;
using System.Web.Mvc;
using DashBoard.Models;
using DashBoard.services;
using DashBoard.Filters;

namespace DashBoard.Controllers
{
    [Authorize]
    [ProviderOnly]
    public class ProfileController : BaseController
    {
        //private readonly FirebaseRtdbService _fb;

        //public ProfileController()
        //{
        //    var baseUrl = ConfigurationManager.AppSettings["FirebaseBaseUrl"];
        //    var credPath = System.Web.Hosting.HostingEnvironment.MapPath("~/App_Data/firebase-key.json");
        //    _fb = new FirebaseRtdbService(baseUrl, credPath);
        //}

        // GET /Profile/Complete
        public async Task<ActionResult> Complete()
        {
            var uid = Session["uid"] as string;
            if (string.IsNullOrEmpty(uid)) return RedirectToAction("Login", "Auth");

            var existing = await _fb.GetAsync<SIGNUP>($"App/User/{uid}") ?? new SIGNUP();

            var vm = new CompleteProfileViewModel
            {
                FirstName = existing.FirstName,
                SecondName = existing.SecondName,
                LastName = existing.LastName,
                Country = existing.Country,
                City = existing.City,
                Region = existing.Region,
                PhoneNumber = existing.PhoneNumber,
                Email = existing.Email
            };

            return View(vm);
        }

        // POST /Profile/Complete
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<ActionResult> Complete(CompleteProfileViewModel vm)
        {
            var uid = Session["uid"] as string;
            if (string.IsNullOrEmpty(uid)) return RedirectToAction("Login", "Auth");
            if (!ModelState.IsValid) return View(vm);

            var existing = await _fb.GetAsync<SIGNUP>($"App/User/{uid}") ?? new SIGNUP();

            existing.FirstName = vm.FirstName?.Trim();
            existing.SecondName = vm.SecondName?.Trim();
            existing.LastName = vm.LastName?.Trim();
            existing.Country = vm.Country;
            existing.City = vm.City;
            existing.Region = vm.Region?.Trim();

            // Ensure DateOfRegistration exists (no CreatedAt migration anymore)
            if (existing.DateOfRegistration == null)
                existing.DateOfRegistration = DateTime.UtcNow;

            await _fb.PutAsync($"App/User/{uid}", existing);
            Session["profile"] = existing;

            return RedirectToAction("Index", "Estates");
        }
    }
}
