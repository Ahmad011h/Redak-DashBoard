using System;
using System.Collections.Generic;

namespace DashBoard.Models
{
    public class Post
    {
        public string PostId { get; set; }

        public string userId { get; set; }
        public string userName { get; set; }
        public string userType { get; set; }
        public string typeAccount { get; set; }

        public string EstateID { get; set; }
        public string EstateType { get; set; }
        public string Username { get; set; }    // estate name (Arabic or English)

        public string Description { get; set; }
        public long Date { get; set; }   // milliseconds since epoch (UTC)        
        public string Status { get; set; }      // "0","1","Rejected"

        public List<string> ImageUrls { get; set; }
        public List<string> VideoUrls { get; set; }

        public LikesRoot likes { get; set; }
        public CommentsRoot comments { get; set; }
    }

    public class LikesRoot
    {
        public int count { get; set; } = 0;
        public Dictionary<string, bool> users { get; set; } = new Dictionary<string, bool>();
    }

    public class CommentsRoot
    {
        public int count { get; set; } = 0;
        public Dictionary<string, CommentItem> list { get; set; } = new Dictionary<string, CommentItem>();
    }

    public class CommentItem
    {
        public bool isRepliesExpanded { get; set; } = false;
        public string text { get; set; }
        public long timestamp { get; set; }
        public string userId { get; set; }
        public string userName { get; set; }
        public string userProfileImage { get; set; } = "";
        public LikesRoot likes { get; set; } = new LikesRoot();
    }

    /// <summary>Generates Firebase-like push IDs (20 chars, time-ordered)</summary>
    internal static class FirebasePushId
    {
        private const string PUSH_CHARS = "-0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ_abcdefghijklmnopqrstuvwxyz";
        public static string Generate()
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var timeStampChars = new char[8];
            for (int i = 7; i >= 0; i--)
            {
                timeStampChars[i] = PUSH_CHARS[(int)(now % 64)];
                now = (long)Math.Floor(now / 64.0);
            }
            var rand = Guid.NewGuid().ToByteArray();
            var id = new char[20];
            Array.Copy(timeStampChars, id, 8);
            for (int i = 0; i < 12; i++)
                id[8 + i] = PUSH_CHARS[rand[i] & 0x3F];
            return new string(id);
        }
    }
}