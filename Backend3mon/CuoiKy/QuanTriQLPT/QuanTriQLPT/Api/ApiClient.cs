using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace QuanTriQLPT.Api
{
    /// <summary>Lỗi do server trả về (thông báo tiếng Việt của server) hoặc lỗi mạng (Status = 0).</summary>
    public class ApiException : Exception
    {
        public int Status { get; }
        public ApiException(int status, string message) : base(message) { Status = status; }
    }

    /// <summary>
    /// KẾT NỐI SERVER cho ứng dụng quản trị:
    ///  • Mỗi request gắn X-App-RSA-Payload = RSA-2048 (PKCS#1 v1.5) mã hóa thời điểm gửi (ms) bằng khóa công khai của server
    ///    => server chống phát lại (±60 giây) và từ chối client không có khóa.
    ///  • JWT chỉ nằm trong RAM (không ghi đĩa); đăng xuất / tắt ứng dụng là mất.
    ///  • Server báo 401 (hết phiên, tài khoản bị khóa) => phát sự kiện <see cref="PhienKetThuc"/> để về màn đăng nhập.
    ///  • Một HttpClient dùng chung (pool kết nối, nén gzip/brotli).
    /// </summary>
    public static class ApiClient
    {
        private const string ServerPublicKey =
            "MIIBIjANBgkqhkiG9w0BAQEFAAOCAQ8AMIIBCgKCAQEAk4kLuC4HHJPFGn0oO930xw7jf4jJ64drNpRb0WrP1V71a6JCkpfusYIWYRsO4msbus8VqskMkXh1mZaEPs/OG/26vav63MHLRDSNOw8ng99OAeoI2mHuA8LcZD6kb+XkbQ3tGrCN8hqkGYzgL6cvHxbTV9MqNZxNru2brkd5QQgSPZLKhk8MTYgQxoX2Ml4yHCy5AASDjdAOlrhgTjpo/gw2oK+zx/GJHqGuIU50qVPVWclDBf31MxIx3JvRJO+VHpYE5JCOXZ8pFpjU/QB8upPMsQpJ0Nc16Obn+hOkk3YliWt0A9FAhiGfUZcMhG2D6mGV8+/Ai22BFtqE3Y9EFQIDAQAB";

        private static readonly RSA Rsa = TaoRsa();
        private static readonly HttpClient Http = new(new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            MaxConnectionsPerServer = 8,
        })
        { Timeout = TimeSpan.FromSeconds(40) };

        public static string BaseUrl { get; private set; } = "http://localhost:8080";
        public static string Token { get; private set; }
        public static string Email { get; private set; }
        public static string FullName { get; private set; }
        public static string Role { get; private set; }
        public static DateTime DangNhapLuc { get; private set; }
        public static int IdleLockMinutes { get; private set; } = 15;

        /// <summary>Phiên kết thúc do server (401). Tham số: thông báo.</summary>
        public static event Action<string> PhienKetThuc;

        public static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

        static ApiClient()
        {
            try
            {
                var f = Path.Combine(AppContext.BaseDirectory, "quantri.json");
                if (File.Exists(f))
                {
                    var j = JsonNode.Parse(File.ReadAllText(f));
                    var url = j?["serverUrl"]?.ToString();
                    if (!string.IsNullOrWhiteSpace(url)) BaseUrl = url.TrimEnd('/');
                    if (j?["idleLockMinutes"] is JsonValue v && v.TryGetValue(out int m) && m > 0) IdleLockMinutes = m;
                }
            }
            catch { /* giữ mặc định */ }
            Http.DefaultRequestHeaders.UserAgent.ParseAdd("QLPT-QuanTri/1.0");
        }

        private static RSA TaoRsa()
        {
            var r = RSA.Create();
            r.ImportSubjectPublicKeyInfo(Convert.FromBase64String(ServerPublicKey), out _);
            return r;
        }

        private static string BatTay()
        {
            var ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString();
            return Convert.ToBase64String(Rsa.Encrypt(Encoding.UTF8.GetBytes(ts), RSAEncryptionPadding.Pkcs1));
        }

        public static void DatPhien(string token, string email, string fullName, string role)
        {
            Token = token; Email = email; FullName = fullName; Role = role; DangNhapLuc = DateTime.Now;
        }

        /// <summary>Server cấp token mới (sau khi đổi mật khẩu – token cũ hết hiệu lực).</summary>
        public static void DoiToken(string token)
        {
            if (!string.IsNullOrEmpty(token)) Token = token;
        }

        public static void XoaPhien()
        {
            Token = null; Email = null; FullName = null; Role = null;
        }

        // ============================ GỌI API ============================
        public static Task<JsonNode> GetAsync(string path, CancellationToken ct = default) => GuiAsync(HttpMethod.Get, path, null, ct);
        public static Task<JsonNode> PostAsync(string path, object body = null, CancellationToken ct = default) => GuiAsync(HttpMethod.Post, path, body ?? new { }, ct);
        public static Task<JsonNode> PutAsync(string path, object body = null, CancellationToken ct = default) => GuiAsync(HttpMethod.Put, path, body, ct);
        public static Task<JsonNode> DeleteAsync(string path, CancellationToken ct = default) => GuiAsync(HttpMethod.Delete, path, null, ct);

        public static async Task<byte[]> GetBytesAsync(string path, CancellationToken ct = default)
        {
            using var req = TaoRequest(HttpMethod.Get, path);
            using var res = await GuiRawAsync(req, ct);
            await KiemTraAsync(res);
            return await res.Content.ReadAsByteArrayAsync(ct);
        }

        /// <summary>multipart/form-data: phần "data" (JSON) + các tệp.</summary>
        public static async Task<JsonNode> PostMultipartAsync(string path, object data, params (string ten, string tenTep, byte[] noiDung, string kieu)[] tep)
        {
            using var form = new MultipartFormDataContent();
            if (data != null)
            {
                var p = new StringContent(JsonSerializer.Serialize(data), Encoding.UTF8, "application/json");
                form.Add(p, "data");
            }
            foreach (var t in tep)
            {
                if (t.noiDung == null) continue;
                var b = new ByteArrayContent(t.noiDung);
                b.Headers.ContentType = new MediaTypeHeaderValue(t.kieu ?? "image/jpeg");
                form.Add(b, t.ten, t.tenTep);
            }
            using var req = TaoRequest(HttpMethod.Post, path);
            req.Content = form;
            using var res = await GuiRawAsync(req, default);
            return await DocAsync(res);
        }

        private static async Task<JsonNode> GuiAsync(HttpMethod m, string path, object body, CancellationToken ct)
        {
            using var req = TaoRequest(m, path);
            if (body != null)
            {
                var json = body is JsonNode n ? n.ToJsonString() : JsonSerializer.Serialize(body);
                req.Content = new StringContent(json, Encoding.UTF8, "application/json");
            }
            using var res = await GuiRawAsync(req, ct);
            return await DocAsync(res);
        }

        private static HttpRequestMessage TaoRequest(HttpMethod m, string path)
        {
            var req = new HttpRequestMessage(m, BaseUrl + path);
            req.Headers.Add("X-App-RSA-Payload", BatTay());
            if (Token != null) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
            req.Headers.Accept.ParseAdd("application/json");
            return req;
        }

        private static async Task<HttpResponseMessage> GuiRawAsync(HttpRequestMessage req, CancellationToken ct)
        {
            try
            {
                return await Http.SendAsync(req, HttpCompletionOption.ResponseContentRead, ct).ConfigureAwait(false);
            }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested)
            {
                throw new ApiException(0, "Máy chủ không phản hồi. Vui lòng thử lại.");
            }
            catch (HttpRequestException)
            {
                throw new ApiException(0, "Không kết nối được máy chủ (" + BaseUrl + "). Kiểm tra server đã chạy chưa.");
            }
        }

        private static async Task<JsonNode> DocAsync(HttpResponseMessage res)
        {
            await KiemTraAsync(res);
            var s = await res.Content.ReadAsStringAsync();
            if (string.IsNullOrWhiteSpace(s)) return null;
            var ct = res.Content.Headers.ContentType?.MediaType ?? "";
            if (ct.Contains("json") || s.TrimStart().StartsWith("{") || s.TrimStart().StartsWith("["))
            {
                try { return JsonNode.Parse(s); } catch { /* chuỗi thường */ }
            }
            return JsonValue.Create(s);
        }

        private static async Task KiemTraAsync(HttpResponseMessage res)
        {
            if (res.IsSuccessStatusCode) return;
            var s = (await res.Content.ReadAsStringAsync()).Trim();
            string msg = s;
            try
            {
                var j = JsonNode.Parse(s);
                msg = j?["message"]?.ToString() ?? j?["error"]?.ToString() ?? s;
            }
            catch { /* chuỗi thường */ }
            int st = (int)res.StatusCode;
            if (string.IsNullOrWhiteSpace(msg))
                msg = st switch
                {
                    401 => "Phiên đăng nhập đã hết hạn",
                    403 => "Bạn không có quyền thực hiện thao tác này",
                    404 => "Không tìm thấy dữ liệu",
                    429 => "Thao tác quá nhanh, vui lòng thử lại sau ít phút",
                    _ => "Lỗi máy chủ (" + st + ")"
                };
            if (msg.Length > 400) msg = msg[..400] + "…";
            if (st == 401 && Token != null)
            {
                // Bị khóa / mật khẩu vừa đổi ở máy khác: hiện đúng lý do của server thay vì "phiên hết hạn"
                bool khoa = (res.Headers.TryGetValues("X-Account-Locked", out var v) && v.Contains("1"))
                            || (res.Headers.TryGetValues("X-Session-Revoked", out var r) && r.Contains("1"));
                XoaPhien();
                PhienKetThuc?.Invoke(khoa ? msg : "Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại.");
            }
            throw new ApiException(st, msg);
        }
    }

    /// <summary>Tiện ích đọc JsonNode an toàn.</summary>
    public static class J
    {
        public static string S(this JsonNode n, string key) => n?[key] is JsonNode v ? (v is JsonValue ? v.ToString() : v.ToJsonString()) : "";
        public static long L(this JsonNode n, string key) => n?[key] is JsonValue v && long.TryParse(v.ToString(), out var x) ? x : 0;
        public static long? LN(this JsonNode n, string key) => n?[key] is JsonValue v && long.TryParse(v.ToString(), out var x) ? x : null;
        public static decimal D(this JsonNode n, string key) =>
            n?[key] is JsonValue v && decimal.TryParse(v.ToString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var x) ? x : 0;
        public static bool B(this JsonNode n, string key) => n?[key] is JsonValue v && v.ToString().Equals("true", StringComparison.OrdinalIgnoreCase);
        public static JsonArray A(this JsonNode n, string key) => n?[key] as JsonArray ?? new JsonArray();
        public static IEnumerable<JsonNode> Items(this JsonNode n) => n as JsonArray ?? (IEnumerable<JsonNode>)Array.Empty<JsonNode>();
    }
}
