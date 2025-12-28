using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using Google.Apis.Auth.OAuth2;
using Newtonsoft.Json;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;

namespace DashBoard.services
{
    public class FirebaseRtdbService
    {
        private readonly string _baseUrl;        // e.g. https://your-db.firebaseio.com
        private readonly string _credFilePath;   // full path to App_Data/firebase-key.json
        private readonly string _dbAuth;          // can be empty
        private static readonly HttpClient _http = new HttpClient();

        public FirebaseRtdbService(string baseUrl, string dbAuth, string credFilePath)
        {
            if (string.IsNullOrWhiteSpace(baseUrl))
                throw new ArgumentException("baseUrl is required", nameof(baseUrl));
            if (string.IsNullOrWhiteSpace(credFilePath))
                throw new ArgumentException("credFilePath is required", nameof(credFilePath));

            _baseUrl = baseUrl.TrimEnd('/');
            _dbAuth = dbAuth ?? string.Empty;
            _credFilePath = credFilePath;
        }

        private async Task<string> GetAccessTokenAsync()
        {
            var credential = await Google.Apis.Auth.OAuth2.GoogleCredential
                                .FromFile(_credFilePath)
                                .CreateScoped(new[] { "https://www.googleapis.com/auth/firebase.database", "https://www.googleapis.com/auth/userinfo.email" })
                                .UnderlyingCredential
                                .GetAccessTokenForRequestAsync();
            return credential;
        }

        private async Task<HttpRequestMessage> BuildRequestAsync(HttpMethod method, string pathWithJsonExt, HttpContent content = null)
        {
            // RTDB REST requires .json at the end of the path
            var url = $"{_baseUrl}/{pathWithJsonExt.TrimStart('/')}";
            var req = new HttpRequestMessage(method, url) { Content = content };
            var token = await GetAccessTokenAsync();
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return req;
        }

        // GET /path.json  -> T
        public async Task<T> GetAsync<T>(string path)
        {
            // Put .json BEFORE any query string
            string finalPath;
            if (path.Contains("?"))
            {
                var parts = path.Split(new[] { '?' }, 2);
                var basePath = parts[0];
                var qs = parts[1];
                if (!basePath.EndsWith(".json")) basePath += ".json";
                finalPath = basePath + "?" + qs;
            }
            else
            {
                finalPath = path.EndsWith(".json") ? path : path + ".json";
            }

            var req = await BuildRequestAsync(HttpMethod.Get, finalPath);
            var resp = await _http.SendAsync(req);

            // <<< helpful diagnostics: include Firebase's error text
            if (!resp.IsSuccessStatusCode)
            {
                var body = await resp.Content.ReadAsStringAsync();
                throw new HttpRequestException(
                    $"GET {finalPath} => {(int)resp.StatusCode} {resp.ReasonPhrase}. Body: {body}");
            }

            var json = await resp.Content.ReadAsStringAsync();
            return string.IsNullOrWhiteSpace(json) ? default(T) : JsonConvert.DeserializeObject<T>(json);
        }
        //public async Task<T> GetAsync<T>(string path)
        //{
        //    var req = await BuildRequestAsync(HttpMethod.Get, path.EndsWith(".json") ? path : path + ".json");
        //    var resp = await _http.SendAsync(req);
        //    resp.EnsureSuccessStatusCode();
        //    var json = await resp.Content.ReadAsStringAsync();
        //    return string.IsNullOrWhiteSpace(json) ? default(T) : JsonConvert.DeserializeObject<T>(json);
        //}

        // PUT /path.json  (create/replace)
        public async Task PutAsync<T>(string path, T data)
        {
            var body = new StringContent(JsonConvert.SerializeObject(data));
            body.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            var req = await BuildRequestAsync(HttpMethod.Put, path.EndsWith(".json") ? path : path + ".json", body);
            var resp = await _http.SendAsync(req);
            resp.EnsureSuccessStatusCode();
        }

        // PATCH /path.json  (partial update)
        public async Task PatchAsync(string path, object partial)
        {
            var body = new StringContent(JsonConvert.SerializeObject(partial));
            body.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            var method = new HttpMethod("PATCH");
            var req = await BuildRequestAsync(method, path.EndsWith(".json") ? path : path + ".json", body);
            var resp = await _http.SendAsync(req);
            resp.EnsureSuccessStatusCode();
        }

        // POST /path.json  (push; returns generated key)
        public async Task<string> PostAsync<T>(string path, T data)
        {
            var body = new StringContent(JsonConvert.SerializeObject(data));
            body.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            var req = await BuildRequestAsync(HttpMethod.Post, path.EndsWith(".json") ? path : path + ".json", body);
            var resp = await _http.SendAsync(req);
            resp.EnsureSuccessStatusCode();
            var json = await resp.Content.ReadAsStringAsync();
            var obj = JsonConvert.DeserializeObject<dynamic>(json);
            return (string)obj.name; // Firebase returns { "name": "-NxKey..." }
        }

        // DELETE /path.json
        public async Task DeleteAsync(string path)
        {
            var req = await BuildRequestAsync(HttpMethod.Delete, path.EndsWith(".json") ? path : path + ".json");
            var resp = await _http.SendAsync(req);
            resp.EnsureSuccessStatusCode();
        }
    }
}