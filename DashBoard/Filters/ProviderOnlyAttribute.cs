using System.Web;
using System.Web.Mvc;
using System.Web.Routing;

namespace DashBoard.Filters
{
    public class ProviderOnlyAttribute : AuthorizeAttribute
    {
        protected override bool AuthorizeCore(HttpContextBase httpContext)
        {
            // We set this in the Login action when TypeUser == "2"
            return (httpContext.Session?["isProvider"] as bool?) == true;
        }

        protected override void HandleUnauthorizedRequest(AuthorizationContext filterContext)
        {
            // show a friendly message on the login page
            filterContext.Controller.TempData["loginError"] =
                "This account is not a provider. Please use the Redak application for users.";

            filterContext.Result = new RedirectToRouteResult(
                new RouteValueDictionary(new { controller = "Auth", action = "Login" }));
        }
    }
}