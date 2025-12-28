using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Web;
using System.Web.Mvc;
using System.Web.Routing;

namespace DashBoard.Controllers
{
    public class LanguageController : BaseController
    {
        // GET: Language
        public ActionResult Change(String Language, string ur)
        {
            //ur = Request.UrlReferrer.ToString();
            //Uri MyUrl = Request.UrlReferrer;
            //Response.Write("Referrer URL Port: " + Server.HtmlEncode(MyUrl.Port.ToString()) + "<br>");
            //Response.Write("Referrer URL Protocol: " + Server.HtmlEncode(MyUrl.Scheme) + "<br>");

            ////ur = HttpContext.Request.Url.AbsolutePath.Split('/').Last().Split('.')[0];
            //var urr = ur.Split('/').Last().Split('.')[0];
            ////var ur1r = ur.Split('/').First().Split('.')[0];
            ////var a = RouteData.Route.GetRouteData(this.HttpContext).Values["controller"].ToString();
            ////var controller = (Request.UrlReferrer.Segments.Skip(1).Take(1).SingleOrDefault() ?? "Home").Trim('/');


            var fullUrl = Request.UrlReferrer.ToString();
            var questionMarkIndex = fullUrl.IndexOf('?');
            string queryString = null;
            string url = fullUrl;
            if (questionMarkIndex != -1) // There is a QueryString
            {
                url = fullUrl.Substring(0, questionMarkIndex);
                queryString = fullUrl.Substring(questionMarkIndex + 1);
            }

            // Arranges
            var request = new HttpRequest(null, url, queryString);
            var response = new HttpResponse(new StringWriter());
            var httpContext = new HttpContext(request, response);

            var routeDataa = RouteTable.Routes.GetRouteData(new HttpContextWrapper(httpContext));

            // Extract the data    
            var values = routeDataa.Values;
            var controllerName = values["controller"].ToString();
            var actionName = values["action"].ToString();
            var areaName = values["area"];

            if (Language != null)
            {
                Thread.CurrentThread.CurrentCulture = CultureInfo.CreateSpecificCulture(Language);
                Thread.CurrentThread.CurrentUICulture = new CultureInfo(Language);
            }
            HttpCookie cookie = new HttpCookie("Language");
            cookie.Value = Language;
            Response.Cookies.Add(cookie);
            ViewBag.msg = cookie.Value.ToString();
            return RedirectToAction(actionName, controllerName, new { Language = cookie.Value });
        }

    }
}