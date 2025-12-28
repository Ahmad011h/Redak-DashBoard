using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Mvc;
using DashBoard.Models;
using DashBoard.services;
using QRCoder;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;


namespace DashBoard.Controllers
{
    public class CheckInController : BaseController
    {
        // GET: /CheckIn/Generate
        public async Task<ActionResult> Generate(string estateId = null)
        {
            var uid = Session["uid"] as string;
            if (string.IsNullOrEmpty(uid))
                return RedirectToAction("Login", "Auth");

            // load the estates that belong to this provider
            var vm = await LoadMyEstates(uid);

            // if user picked one, build QR for it
            if (!string.IsNullOrWhiteSpace(estateId))
            {
                var estate = vm.Estates.FirstOrDefault(e => e.Id == estateId);
                if (estate != null)
                {
                    // duration: restaurant/coffee 3h, hotel 24h
                    int hours = 3;
                    if (estate.Type == "1") // hotel
                        hours = 24;

                    var now = DateTime.UtcNow;
                    var expires = now.AddHours(hours);

                    // this is what mobile app will scan
                    // NOTE: keep it VERY simple
                    var payload = "estate:" + estate.Id;

                    // create QR as base64
                    string qr = QrHelper.CreatePngDataUrl(payload);

                    vm.SelectedEstateId = estate.Id;
                    vm.SelectedEstateLabel = estate.Label;
                    vm.SelectedEstateType = estate.Type;
                    vm.DurationHours = hours;
                    vm.ExpiresAtText = expires.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
                    vm.QrImageUrl = qr;
                    vm.CheckInUrl = payload;

                    // write to RTDB:
                    // App/EstateChats/<estateId>/activeUsers -> empty (fresh)
                    // and maybe store "lastGeneratedAt"
                    await _fb.PutAsync<object>(
                        "App/EstateChats/" + estate.Id + "/activeUsers",
                        new Dictionary<string, object>()
                    );
                    await _fb.PatchAsync("App/EstateChats/" + estate.Id,
                        new { lastGeneratedAt = now.ToString("o"), expiresAt = expires.ToString("o") });
                }
            }

            return View(vm);
        }

        // loads provider's estates and maps type to 1/2/3 WITHOUT C# 8 switch
        private async Task<GenerateQrViewModel> LoadMyEstates(string uid)
        {
            var result = new GenerateQrViewModel();

            foreach (var cat in new[] { "Hottel", "Coffee", "Restaurant" })
            {
                var path = "App/Estate/" + cat;
                var map = await _fb.GetAsync<Dictionary<string, Estate>>(path)
                          ?? new Dictionary<string, Estate>();

                foreach (var kv in map)
                {
                    var e = kv.Value;
                    if (e == null) continue;
                    if (!string.Equals(e.IDUser, uid, StringComparison.Ordinal)) continue;

                    // map cat -> numeric type
                    string type = "";
                    if (string.Equals(cat, "Hottel", StringComparison.OrdinalIgnoreCase))
                        type = "1";
                    else if (string.Equals(cat, "Coffee", StringComparison.OrdinalIgnoreCase))
                        type = "2";
                    else if (string.Equals(cat, "Restaurant", StringComparison.OrdinalIgnoreCase))
                        type = "3";

                    result.Estates.Add(new GenerateQrEstateItem
                    {
                        Id = kv.Key,
                        Label = cat + " #" + kv.Key + " - " +
                                (!string.IsNullOrWhiteSpace(e.NameEn) ? e.NameEn : e.NameAr),
                        Type = type
                    });
                }
            }

            return result;
        }
    }

    // tiny helper for QR


    internal static class QrHelper
    {
        // this returns: data:image/png;base64,....
        public static string CreatePngDataUrl(string text)
        {
            // 1) create QR data
            var qrGen = new QRCodeGenerator();
            var data = qrGen.CreateQrCode(text, QRCodeGenerator.ECCLevel.Q);

            // 2) render to bitmap
            var qrCode = new QRCode(data);
            using (Bitmap bmp = qrCode.GetGraphic(12))   // 12 = pixels per module → nice and sharp
            using (var ms = new MemoryStream())
            {
                bmp.Save(ms, ImageFormat.Png);
                var b64 = Convert.ToBase64String(ms.ToArray());
                return "data:image/png;base64," + b64;
            }
        }
    }
}