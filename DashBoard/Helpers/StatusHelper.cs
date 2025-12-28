// Helpers/StatusHelper.cs
namespace DashBoard.Helpers
{
    public static class StatusHelper
    {
        public static string Text(string s)
            => s == "1" ? "Under process"
             : s == "2" ? "Accepted"
             : s == "3" ? "Rejected"
             : (s ?? "");

        public static bool IsAccepted(string s) => s == "2";
    }
}