using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;
using DashBoard.Models;
using DashBoard.services;
using Google.Apis.Auth.OAuth2;
using Google.Cloud.Storage.V1;
using DashBoard.Filters;
using DashBoard.Helpers;

namespace DashBoard.Controllers
{
    [Authorize]
    [ProviderOnly]
    public class PostsController : BaseController
    {
        //private readonly FirebaseRtdbService _fb;
        private const string BASE = "App/AllPosts";

        private static string BucketName =>
            ConfigurationManager.AppSettings["FirebaseStorageBucket"] ?? "gs://dmbook-db210.appspot.com";

        //public PostsController()
        //{
        //    var baseUrl = ConfigurationManager.AppSettings["FirebaseBaseUrl"];
        //    var credPath = System.Web.Hosting.HostingEnvironment.MapPath("~/App_Data/firebase-key.json");
        //    _fb = new FirebaseRtdbService(baseUrl, credPath);
        //}

        // ---------- helpers ----------
        private async Task<SIGNUP> GetProfileAsync(string uid)
            => await _fb.GetAsync<SIGNUP>($"App/User/{uid}");

        private StorageClient GetStorage()
        {
            var credPath = System.Web.Hosting.HostingEnvironment.MapPath("~/App_Data/firebase-key.json");
            var credential = GoogleCredential.FromFile(credPath)
                .CreateScoped("https://www.googleapis.com/auth/devstorage.read_write");
            return StorageClient.Create(credential);
        }

        private async Task<string> UploadAsync(StorageClient storage, string objectName, Stream data, string contentType)
        {
            var token = Guid.NewGuid().ToString();
            var obj = new Google.Apis.Storage.v1.Data.Object
            {
                Bucket = BucketName,
                Name = objectName,
                ContentType = contentType,
                Metadata = new Dictionary<string, string> { { "firebaseStorageDownloadTokens", token } }
            };
            await storage.UploadObjectAsync(obj, data);
            var escaped = Uri.EscapeDataString(objectName);
            return $"https://firebasestorage.googleapis.com/v0/b/{BucketName}/o/{escaped}?alt=media&token={token}";
        }

        // ---------- list feed ----------
        public async Task<ActionResult> Index()
        {
            var uid = Session["uid"] as string;
            if (string.IsNullOrEmpty(uid)) return RedirectToAction("Login", "Auth");

            const string BASE = "App/AllPosts";
            var map = await _fb.GetAsync<Dictionary<string, Post>>(BASE) ?? new Dictionary<string, Post>();

            var posts = map
                .Select(kv => { var p = kv.Value; if (p != null) p.PostId = kv.Key; return p; })
                // >>> ONLY accepted posts (Status == "1")
                .Where(p => p != null && string.Equals(p.Status, "1", StringComparison.Ordinal))
                .OrderByDescending(p => p.Date)
                .Take(200)
                .ToList();

            // Friendly status text: 0=Under process, 1=Accepted, 2=Rejected
            ViewBag.StatusText = new Func<string, string>(s =>
                s == "1" ? "Accepted" :
                s == "0" ? "Under process" :
                s == "2" ? "Rejected" : (s ?? "")
            );
            ViewBag.MyUserId = uid;

            // Build the set of estate keys that THIS user owns (cat|id)
            var myEstateKeys = new List<string>();
            foreach (var cat in new[] { "Restaurant", "Coffee", "Hottel" })
            {
                var emap = await _fb.GetAsync<Dictionary<string, Estate>>($"App/Estate/{cat}")
                           ?? new Dictionary<string, Estate>();
                foreach (var kv in emap)
                    if (kv.Value?.IDUser == uid)
                        myEstateKeys.Add($"{cat}|{kv.Key}");
            }
            ViewBag.OwnerEstateKeys = myEstateKeys;   // used by the view to show/hide Delete

            return View(posts);
        }
        // DELETE a post you own
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<ActionResult> Delete(string id)
        {
            var uid = Session["uid"] as string;
            if (string.IsNullOrEmpty(uid)) return RedirectToAction("Login", "Auth");
            if (string.IsNullOrWhiteSpace(id)) return RedirectToAction("Index");

            const string BASE = "App/AllPosts";
            var post = await _fb.GetAsync<Post>($"{BASE}/{id}");
            if (post == null)
            {
                TempData["ok"] = "Post not found.";
                return RedirectToAction("Index");
            }

            bool isAuthor = string.Equals(post.userId, uid, StringComparison.Ordinal);
            bool isOwner = false;

            // owner if the estate referenced by the post belongs to me
            if (!string.IsNullOrWhiteSpace(post.EstateType) && !string.IsNullOrWhiteSpace(post.EstateID))
            {
                var estate = await _fb.GetAsync<Estate>($"App/Estate/{post.EstateType}/{post.EstateID}");
                isOwner = (estate?.IDUser == uid);
            }

            if (!(isAuthor || isOwner))
            {
                TempData["ok"] = "You can only delete your own posts (or posts from your estates).";
                return RedirectToAction("Index");
            }

            await _fb.DeleteAsync($"{BASE}/{id}");
            TempData["ok"] = "Post deleted.";
            return RedirectToAction("Index");
        }
        // ---------- create ----------
        [HttpGet]
        public async Task<ActionResult> Create()
        {
            var uid = Session["uid"] as string;
            if (string.IsNullOrEmpty(uid)) return RedirectToAction("Login", "Auth");

            var scope = ReadScope();
            if (!scope.IsAll)
            {
                // manager mode: lock to the chosen estate
                ViewBag.PreSelected = new { id = scope.Id, cat = scope.Cat, label = $"{scope.Cat} #{scope.Id}" };
                ViewBag.MyEstates = new object[0]; // keep the view code simple
            }
            else
            {
                // your existing code to fill ViewBag.MyEstates (owner may choose any)
                // ... (keep what you already have)
            var cats = new[] { "Restaurant", "Coffee", "Hottel" };
            var estates = new List<DashBoard.Models.Estate>();

            foreach (var cat in cats)
            {
                var map = await _fb.GetAsync<Dictionary<string, Estate>>($"App/Estate/{cat}")
                          ?? new Dictionary<string, Estate>();

                foreach (var kv in map)
                {
                    var e = kv.Value;
                    if (e?.IDUser == uid)
                    {
                        // keep your real names on the real model
                        e.IDEstate = kv.Key;       // convenience for the view
                        e.Category = cat;
                        estates.Add(e);
                    }
                }
            }

            ViewBag.MyEstates = estates;      // stays the same key
            }
          
            ViewBag.Bucket = BucketName;
            return View();
        }
        // Map "0"/"1"/"-1" -> friendly text for the view
        private static string StatusText(string s)
            => s == "1" ? "accepted" : (s == "-1" ? "rejected" : "under process");

        // Read any string field from App/User/<uid> with multiple key fallbacks
        private async Task<string> GetUserFieldAsync(string uid, params string[] keys)
        {
            var dict = await _fb.GetAsync<Dictionary<string, object>>($"App/User/{uid}")
                       ?? new Dictionary<string, object>();
            foreach (var k in keys)
            {
                if (dict.TryGetValue(k, out var v) && v != null)
                    return v.ToString();
            }
            return "";
        }
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<ActionResult> Create(
            string EstateID, string EstateType,
            string Description,
            IEnumerable<HttpPostedFileBase> MediaFiles // images or videos mixed
        )
        {

            var uid = Session["uid"] as string;
            // pull userType & typeAccount from the user's profile with safe key fallbacks
            var userType = await GetUserFieldAsync(uid, "UserType", "userType", "Type");
            var typeAccount = await GetUserFieldAsync(uid, "typeAccount", "TypeAccount", "AccountType");

            // timestamp when the post is created (ms since epoch)
            var createdAtMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if (string.IsNullOrEmpty(uid)) return RedirectToAction("Login", "Auth");

            if (string.IsNullOrWhiteSpace(EstateID) || string.IsNullOrWhiteSpace(EstateType))
            {
                TempData["ok"] = "Please choose an estate.";
                return RedirectToAction("Create");
            }

            // get estate for display name
            var est = await _fb.GetAsync<Estate>($"App/Estate/{EstateType}/{EstateID}");
            var estateName = est == null ? "" : (!string.IsNullOrWhiteSpace(est.NameAr) ? est.NameAr : est.NameEn);

            var prof = await GetProfileAsync(uid);
            var userFullName = string.Join(" ", new[] { prof?.FirstName, prof?.SecondName, prof?.LastName }.Where(s => !string.IsNullOrWhiteSpace(s))).Trim();

            var postId = FirebasePushId.Generate();
            var storage = GetStorage();

            var imageUrls = new List<string>();
            var videoUrls = new List<string>();
            int imgIndex = 0, vidIndex = 0;

            if (MediaFiles != null)
            {
                foreach (var f in MediaFiles)
                {
                    if (f == null || f.ContentLength <= 0) continue;
                    var ct = f.ContentType ?? "application/octet-stream";
                    var ext = Path.GetExtension(f.FileName);
                    if (string.IsNullOrWhiteSpace(ext)) ext = ct.StartsWith("video/") ? ".mp4" : ".jpg";

                    string objectName;
                    if (ct.StartsWith("video/", StringComparison.OrdinalIgnoreCase))
                    {
                        objectName = $"post_videos/{postId}/{vidIndex}{ext}";
                        using (var s = f.InputStream)
                            videoUrls.Add(await UploadAsync(storage, objectName, s, ct));
                        vidIndex++;
                    }
                    else if (ct.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                    {
                        objectName = $"post_images/{postId}/{imgIndex}{ext}";
                        using (var s = f.InputStream)
                            imageUrls.Add(await UploadAsync(storage, objectName, s, ct));
                        imgIndex++;
                    }
                }
            }

            var meta = await GetUserMetaAsync(uid);
            var nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            
            // ...build your post
            var post = new Post
            {
                PostId = postId,
                userId = uid,
                userType = "2",          // <— now filled
                typeAccount = typeAccount ?? "",      // <— now filled (if you store it)
                EstateID = EstateID,
                EstateType = EstateType,
                Username = estateName,

                Description = (Description ?? "").Trim(),
                Date = nowMs,  // <-- numeric, not string

                Status = "0",                    // <— under process on creation

                ImageUrls = imageUrls,
                VideoUrls = videoUrls,

                likes = new LikesRoot { count = 0, users = new Dictionary<string, bool>() },
                comments = new CommentsRoot { count = 0, list = new Dictionary<string, CommentItem>() }
            };

            await _fb.PutAsync($"{BASE}/{postId}", post);

            TempData["ok"] = "Post created.";
            return RedirectToAction("Index");
        }

        // Reads profile fields from RTDB with tolerant keys/casing.
        // Returns: fullName, userType, typeAccount, profileImageUrl
        private async Task<(string fullName, string userType, string typeAccount, string profileImageUrl)>
            GetUserMetaAsync(string uid)
        {
            var map = await _fb.GetAsync<Dictionary<string, object>>($"App/User/{uid}")
                      ?? new Dictionary<string, object>();

            string Get(params string[] keys)
            {
                foreach (var k in keys)
                    if (map.TryGetValue(k, out var v) && v != null)
                        return Convert.ToString(v);
                return "";
            }

            var first = Get("FirstName", "firstName");
            var second = Get("SecondName", "secondName");
            var last = Get("LastName", "lastName");
            var full = string.Join(" ", new[] { first, second, last }
                              .Where(s => !string.IsNullOrWhiteSpace(s))).Trim();

            var userType = Get("UserType", "userType");
            var typeAccount = Get("TypeAccount", "typeAccount", "accountType");
            var profileImageUrl = Get("ProfileImageUrl", "profileImageUrl", "ProfileImage", "profileImage");

            return (full, userType, typeAccount, profileImageUrl);
        }

        // ---------- like / unlike ----------
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<ActionResult> ToggleLike(string id)
        {
            var uid = Session["uid"] as string;
            if (string.IsNullOrEmpty(uid)) return RedirectToAction("Login", "Auth");
            if (string.IsNullOrWhiteSpace(id)) return RedirectToAction("Index");

            const string BASE = "App/AllPosts";
            var post = await _fb.GetAsync<Post>($"{BASE}/{id}");
            if (post == null) return RedirectToAction("Index");

            post.likes = post.likes ?? new LikesRoot { count = 0, users = new Dictionary<string, bool>() };

            bool alreadyLiked = post.likes.users != null && post.likes.users.ContainsKey(uid);

            if (alreadyLiked)
            {
                // UNLIKE your own like
                post.likes.users.Remove(uid);
                post.likes.count = Math.Max(0, post.likes.count - 1);
            }
            else
            {
                // LIKE
                if (post.likes.users == null) post.likes.users = new Dictionary<string, bool>();
                post.likes.users[uid] = true;
                post.likes.count += 1;
            }

            await _fb.PutAsync($"{BASE}/{id}/likes", post.likes);

            if (Request.IsAjaxRequest())
                return Json(new { ok = true, liked = !alreadyLiked, count = post.likes.count }, JsonRequestBehavior.AllowGet);

            return RedirectToAction("Index");
        }

        // ---------- add comment ----------
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<ActionResult> AddComment(string id, string text)
        {
            var uid = Session["uid"] as string;
            if (string.IsNullOrEmpty(uid))
                return Json(new { ok = false, error = "auth" }, JsonRequestBehavior.AllowGet);

            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(text))
                return Json(new { ok = false, error = "missing" }, JsonRequestBehavior.AllowGet);

            var post = await _fb.GetAsync<Post>($"{BASE}/{id}");
            if (post == null)
                return Json(new { ok = false, error = "not_found" }, JsonRequestBehavior.AllowGet);

            post.comments = post.comments ?? new CommentsRoot { count = 0, list = new Dictionary<string, CommentItem>() };

            var prof = await GetProfileAsync(uid);
            var fullName = string.Join(" ", new[] { prof?.FirstName, prof?.SecondName, prof?.LastName }.Where(s => !string.IsNullOrWhiteSpace(s)));

            var commentId = FirebasePushId.Generate();
            var item = new CommentItem
            {
                text = text.Trim(),
                timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                userId = uid,
                userName = string.IsNullOrWhiteSpace(fullName) ? "User" : fullName,
                userProfileImage = "",           // fill if you add this field later
                isRepliesExpanded = false,
                likes = new LikesRoot { count = 0, users = new Dictionary<string, bool>() }
            };

            await _fb.PutAsync($"{BASE}/{id}/comments/list/{commentId}", item);
            post.comments.count = (post.comments.count) + 1;
            await _fb.PutAsync($"{BASE}/{id}/comments/count", post.comments.count);

            if (Request.IsAjaxRequest())
                return Json(new
                {
                    ok = true,
                    count = post.comments.count,
                    comment = new { id = commentId, item.userName, item.text, item.timestamp }
                }, JsonRequestBehavior.AllowGet);

            return RedirectToAction("Index");
        }
    }
}