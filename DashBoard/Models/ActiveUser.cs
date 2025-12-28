// Models/ActiveUser.cs
namespace DashBoard.Models
{
    // this matches the picture 1:1
    public class ActiveUser
    {
        public string name { get; set; }
        public string status { get; set; }      // "online"
        public string joinedAt { get; set; }    // ISO
        public string expiresAt { get; set; }   // ISO
    }
}