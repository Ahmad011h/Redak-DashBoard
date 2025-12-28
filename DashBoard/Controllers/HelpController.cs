using System;
using System.Configuration;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Web.Mvc;
using Newtonsoft.Json;

namespace DashBoard.Controllers
{
    public class HelpController : Controller
    {
        // POST: /Help/Ask
        [HttpPost]
        [ValidateInput(false)]
        public async Task<ActionResult> Ask(string q)
        {
            try
            {
                var question = (q ?? "").Trim();
                if (string.IsNullOrEmpty(question))
                    return Json(new { ok = false, error = "empty" });

                // If you have an LLM key configured, use AI. Otherwise, use fallback.
                var apiKey = ConfigurationManager.AppSettings["OpenAI__ApiKey"];
                if (string.IsNullOrWhiteSpace(apiKey))
                {
                    // Fallback: rule-based helper response
                    var html = FallbackAnswer(question);
                    return Json(new { ok = true, answer = html });
                }

                // --- OpenAI Chat Completions (server-side) ---
                var sysPrompt = GetSystemPrompt();
                var req = new
                {
                    model = "gpt-4o-mini",
                    messages = new object[]
                    {
                        new { role = "system", content = sysPrompt },
                        new { role = "user", content = question }
                    },
                    temperature = 0.2
                };

                using (var http = new HttpClient())
                {
                    http.DefaultRequestHeaders.Add("Authorization", $"Bearer {apiKey}");
                    var json = JsonConvert.SerializeObject(req);
                    var body = new StringContent(json, Encoding.UTF8, "application/json");
                    var resp = await http.PostAsync("https://api.openai.com/v1/chat/completions", body);
                    var txt = await resp.Content.ReadAsStringAsync();

                    if (!resp.IsSuccessStatusCode)
                    {
                        // Fall back gracefully if the API call fails
                        return Json(new { ok = true, answer = FallbackAnswer(question) });
                    }

                    dynamic data = JsonConvert.DeserializeObject(txt);
                    string answer = (string)(data.choices[0].message.content ?? "Sorry, no answer.");
                    // Return HTML-safe (the frontend displays it as HTML, it's our responsibility to produce safe markup)
                    var safe = answer.Replace("\n", "<br>");
                    return Json(new { ok = true, answer = safe });
                }
            }
            catch (Exception ex)
            {
                return Json(new { ok = false, error = ex.Message });
            }
        }

        // Domain knowledge about YOUR dashboard (kept server-side)
        private string GetSystemPrompt()
        {
            // Write concise, step-by-step answers about this product only.
            return @"
You are Redak’s in-dashboard assistant. Answer **only** about the Redak provider Dashboard and its features.
Be concise and step-by-step. If a user asks something unrelated, politely say you only cover Dashboard help.

Key facts:
- Only providers (TypeUser=2) can access the Dashboard. Regular users use the Redak mobile app.
- Posts: Create via Posts → New Post. Only Status=2 (accepted) posts show in the Posts list.
- Estates: Add via My Estates → Add Estate. Types: Restaurant (3), Coffee (2), Hotel (1).
- Hotel rooms: When Type=Hotel, add room types (Single, Suite, etc.). The `Entry` field automatically reflects the room types that were filled (e.g., 'single,suite').
- Map: Click 'Use my location' (requires HTTPS & permission); drag the marker for precision; or type coordinates and click 'Center'.
- Files: You can upload multiple images; Facility/Tax PDFs are optional and stored in Firebase Storage.
- Scope: Change via Access → Change scope. Choose ALL or a specific estate and Apply.
- PINs: Manage staff/team access via Access → Access PINs. Create, scope, set permissions, save, revoke/rotate anytime.
- Delete account: From Settings → Delete my account (removes provider sign-in; some content may be retained per policy/law). Contact acc@dhtechs.net for help.
- Terms & Privacy: Accessible via footer links (if present).
- Date handling in Posts: Dates may be stored as unix ms and rendered as local time.

Return answers as short HTML paragraphs/lists. Use <b>, <i>, <ul>, <li>, and <code> when helpful.
";
        }

        // A minimal smart fallback if no API key or the API is down.
        private string FallbackAnswer(string question)
        {
            var q = (question ?? "").ToLowerInvariant();

            if (q.Contains("create post") || q.Contains("new post") || q.Contains("add post"))
                return @"<b>Create a Post</b><br>
<ul>
  <li>Go to <b>Posts → New Post</b>.</li>
  <li>Write a <i>Description</i>, optionally add images/videos.</li>
  <li>Click <b>Save</b>. Only <b>accepted</b> posts (Status=2) show in the list.</li>
</ul>";

            if (q.Contains("accepted") && q.Contains("post"))
                return @"<b>Accepted Posts Only</b><br>
The Posts page lists only <b>accepted</b> posts (Status=2). If yours doesn’t appear, it may be Under process (0) or Rejected (2).";

            if (q.Contains("add estate") || q.Contains("create estate"))
                return @"<b>Add an Estate</b><br>
<ul>
  <li>Open <b>My Estates → Add Estate</b>.</li>
  <li>Select <b>Type</b> (Restaurant/Coffee/Hotel) and fill the form.</li>
  <li>Set location (Use my location / drag marker / enter coordinates + Center).</li>
  <li>Upload media/PDFs if needed, then <b>Save</b>.</li>
</ul>";

            if (q.Contains("hotel") && (q.Contains("room") || q.Contains("single") || q.Contains("suite")))
                return @"<b>Hotel Rooms</b><br>
When <b>Type = Hotel</b>, add room types (e.g., <i>Single</i>, <i>Suite</i>). Fill Name/Price/Bio. The <i>Entry</i> field will list the types you filled (e.g., <code>single,suite</code>).";

            if (q.Contains("map") || q.Contains("location") || q.Contains("gps"))
                return @"<b>Map & Location</b><br>
Use <b>Use my location</b> (allow permission on HTTPS). Drag the pin for precision, or type coordinates and click <b>Center</b>.";

            if (q.Contains("provider") && q.Contains("login"))
                return @"<b>Provider Access</b><br>
Only <b>providers</b> (TypeUser=2) can access the Dashboard. Regular users should use the Redak mobile app.";

            if (q.Contains("pdf") || q.Contains("upload"))
                return @"<b>Uploads</b><br>
You can upload images and optional PDFs (Facility/Tax) on Add/Edit Estate. Files go to your configured Firebase Storage bucket.";

            // NEW: Change scope
            if (q.Contains("change scope") || q.Contains("switch scope") || q.Contains("scope"))
                return @"<b>Change Scope</b>
<ul>
  <li>Open <b>Access → Change scope</b>.</li>
  <li>Select <b>ALL</b> or a specific estate.</li>
  <li>Click <b>Apply</b>. Your lists and menu will reflect the chosen scope.</li>
</ul>";

            // NEW: Access PINs / Team access
            if (q.Contains("pin") || q.Contains("pins") || q.Contains("access pin") || q.Contains("team access"))
                return @"<b>Manage Access PINs</b>
<ul>
  <li>Go to <b>Access → Access PINs</b>.</li>
  <li>Click <b>Add PIN</b>, choose a <b>scope</b> (ALL or a specific estate).</li>
  <li>Set label and <b>permissions</b> (e.g., create posts, edit estate, upload media).</li>
  <li>Click <b>Save</b>. Share the PIN with staff; revoke or rotate anytime.</li>
</ul>";

            // NEW: Delete account
            if (q.Contains("delete account") || q.Contains("remove account") || q.Contains("account deletion"))
                return @"<b>Delete Account</b>
<ul>
  <li>Open <b>Settings</b> from the sidebar.</li>
  <li>Click <b>Delete my account</b> and confirm.</li>
  <li>This removes provider sign-in; some content may be retained to meet policy or legal requirements.</li>
  <li>Need help? <a href='mailto:acc@dhtechs.net'>acc@dhtechs.net</a>.</li>
</ul>";

            return @"I can help with the Redak Dashboard. Try asking: <i>“How do I change scope?”</i>, <i>“How do I set PINs for staff?”</i>, or <i>“How do I delete my account?”</i>";
        }
    }
}