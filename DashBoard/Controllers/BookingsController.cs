using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Mvc;
using DashBoard.Models;

namespace DashBoard.Controllers
{
    public class BookingsController : BaseController
    {
        // GET /Bookings
        // Lists ONLY Restaurant (3) & Coffee (2) bookings for the signed-in provider (IDOwner == uid).
        public async Task<ActionResult> Index(string estateId = null, string status = null)
        {
            var uid = Session["uid"] as string;
            if (string.IsNullOrEmpty(uid)) return RedirectToAction("Login", "Auth");

            var map = await _fb.GetAsync<Dictionary<string, Booking>>("App/Booking/Book")
                      ?? new Dictionary<string, Booking>();

            // Ensure each booking has its key as IDBook
            foreach (var kv in map)
                if (kv.Value != null && string.IsNullOrEmpty(kv.Value.IDBook))
                    kv.Value.IDBook = kv.Key;

            var rows = map.Values
                .Where(b => b != null
                            && string.Equals(b.IDOwner, uid, StringComparison.Ordinal)
                            && (b.Type == "3" || b.Type == "2")) // Restaurant or Coffee
                .Where(b => string.IsNullOrEmpty(estateId) || string.Equals(b.IDEstate, estateId, StringComparison.Ordinal))
                .Where(b => string.IsNullOrEmpty(status) || string.Equals(b.Status, status, StringComparison.Ordinal))
                .OrderByDescending(b => b.StartDate)
                .ThenByDescending(b => b.Clock)
                .ToList();

            // Pass friendly status mapper
            ViewBag.StatusText = new Func<string, string>(s =>
                 s == "1" ? "Under process" :
                 s == "2" ? "Accepted" :
                 s == "3" ? "Rejected" : (s ?? "")
            );

            ViewBag.EstateId = estateId ?? "";
            ViewBag.Status = status ?? "";

            return View(rows);
        }

        // POST /Bookings/Accept  -> set to 2 (Accepted)
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<ActionResult> Accept(string id)
        {
            var uid = Session["uid"] as string;
            if (string.IsNullOrEmpty(uid)) return RedirectToAction("Login", "Auth");
            if (string.IsNullOrWhiteSpace(id)) return RedirectToAction("Index");

            var path = $"App/Booking/Book/{id}";
            var booking = await _fb.GetAsync<Booking>(path);
            if (booking == null || !string.Equals(booking.IDOwner, uid, StringComparison.Ordinal))
                return RedirectToAction("Index");

            await _fb.PatchAsync(path, new { Status = "2" }); // Accepted
            TempData["ok"] = $"Booking #{id} accepted.";
            return RedirectToAction("Index");
        }

        // POST /Bookings/Reject  -> set to 3 (Rejected)
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<ActionResult> Reject(string id)
        {
            var uid = Session["uid"] as string;
            if (string.IsNullOrEmpty(uid)) return RedirectToAction("Login", "Auth");
            if (string.IsNullOrWhiteSpace(id)) return RedirectToAction("Index");

            var path = $"App/Booking/Book/{id}";
            var booking = await _fb.GetAsync<Booking>(path);
            if (booking == null || !string.Equals(booking.IDOwner, uid, StringComparison.Ordinal))
                return RedirectToAction("Index");

            await _fb.PatchAsync(path, new { Status = "3" }); // Rejected
            TempData["ok"] = $"Booking #{id} rejected.";
            return RedirectToAction("Index");
        }
    }
}