using System;
using System.Configuration;
using System.IO;
using System.Web.Hosting;
using System.Web.Mvc;
using DashBoard.Filters;
using System.Web;
using System.Security;

namespace DashBoard.Controllers
{
    [ProviderOnly]
    public abstract class BaseController : Controller
    {
        protected (bool IsAll, string Cat, string Id) ReadScope()
        {
            var s = Session["scope"] as string ?? "ALL";
            if (string.Equals(s, "ALL", StringComparison.OrdinalIgnoreCase))
                return (true, null, null);

            var parts = s.Split('|');
            return parts.Length == 2 ? (false, parts[0], parts[1]) : (true, null, null);
        }

        protected readonly DashBoard.services.FirebaseRtdbService _fb;
        protected DashBoard.services.FirebaseRtdbService Rtdb => _fb;

        protected BaseController()
        {
            var baseUrl = ConfigurationManager.AppSettings["FirebaseBaseUrl"];
            var dbAuth = ConfigurationManager.AppSettings["FirebaseDbAuth"];
            var credVal = ConfigurationManager.AppSettings["FirebaseCredPath"];

            // Resolve to a physical absolute path
            string credPath = credVal;
            if (string.IsNullOrWhiteSpace(credPath))
                credPath = HostingEnvironment.MapPath("~/App_Data/firebase-key.json");
            else if (credPath.StartsWith("~"))
                credPath = HostingEnvironment.MapPath(credPath);
            else if (!Path.IsPathRooted(credPath))
                credPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, credPath);

            if (string.IsNullOrWhiteSpace(baseUrl))
                throw new InvalidOperationException("Missing appSetting FirebaseBaseUrl.");

            if (string.IsNullOrWhiteSpace(credPath))
                throw new InvalidOperationException("FirebaseCredPath resolved to empty.");

            if (!System.IO.File.Exists(credPath))
                throw new FileNotFoundException("Service-account JSON not found.", credPath);

            // (optional) log what we resolved
            System.Diagnostics.Debug.WriteLine("Resolved FirebaseCredPath: " + credPath);

            _fb = new DashBoard.services.FirebaseRtdbService(
                    baseUrl.TrimEnd('/'),
                    dbAuth ?? string.Empty,
                    credPath);
        }
        
    }
}