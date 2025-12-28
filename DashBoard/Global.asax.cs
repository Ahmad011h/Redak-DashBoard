using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using System.Web.Optimization;
using System.Web.Routing;
using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;
using System.Web.Hosting;
using System.Web.Helpers;
using System.Security.Claims;


namespace DashBoard
{
    public class MvcApplication : System.Web.HttpApplication
    {

   
        protected void Application_Start()
        {


            //var credPath = HostingEnvironment.MapPath("~/App_Data/firebase-key.json");

            //if (FirebaseApp.DefaultInstance == null)
            //{
            //    FirebaseApp.Create(new AppOptions
            //    {
            //        Credential = GoogleCredential.FromFile(credPath)
            //    });
            //}

            // 1) Initialize Firebase Admin once
            var credPath = HostingEnvironment.MapPath("~/App_Data/firebase-key.json");
            if (FirebaseApp.DefaultInstance == null)
            {
                FirebaseApp.Create(new AppOptions
                {
                    Credential = GoogleCredential.FromFile(credPath),

                    // Optional but recommended if you use RTDB via Admin SDK:
                    // DatabaseUrl = new Uri(ConfigurationManager.AppSettings["FirebaseBaseUrl"])
                });
            }

            // 2) Usual MVC startup
            AreaRegistration.RegisterAllAreas();
            RouteConfig.RegisterRoutes(RouteTable.Routes);

            //// existing MVC setup...
            //AreaRegistration.RegisterAllAreas();
            //RouteConfig.RegisterRoutes(System.Web.Routing.RouteTable.Routes);
            //// Force a brand-new antiforgery cookie name
            AntiForgeryConfig.CookieName = "dm_af_v2";
            // Make identity mapping explicit (works with Forms/Cookie auth)
            AntiForgeryConfig.UniqueClaimTypeIdentifier = ClaimTypes.NameIdentifier;
        }
        protected void Application_BeginRequest(object sender, EventArgs e)
        {
            HttpCookie cookie = HttpContext.Current.Request.Cookies["Language"];

            if (cookie != null && cookie.Value != null)
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo(cookie.Value);

                System.Threading.Thread.CurrentThread.CurrentUICulture = new System.Globalization.CultureInfo(cookie.Value);



            }
            else
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("en");

                System.Threading.Thread.CurrentThread.CurrentUICulture = new System.Globalization.CultureInfo("en");

            }
        }
    }
}
