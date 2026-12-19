using System.Net.Http.Json;
using System.Text.Json;

internal sealed class CaptchaSolver {
    readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(30) };
    public string ApiKey { get; set; } = "";
    public string Service { get; set; } = "capzy"; // "capzy", "capsolver", "2captcha"

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);

    public async Task<string> SolveArkose(string publicKey, string pageUrl, Func<bool> cancelled) {
        if (!IsConfigured) throw new InvalidOperationException("캡차 API 키를 입력하세요.");

        return Service switch {
            "capzy" => await SolveGeneric("https://api.capzy.ai", "Capzy", publicKey, pageUrl, cancelled),
            "capsolver" => await SolveWithCapSolver(publicKey, pageUrl, cancelled),
            "2captcha" => await SolveWith2Captcha(publicKey, pageUrl, cancelled),
            _ => throw new NotSupportedException($"지원하지 않는 서비스: {Service}")
        };
    }

    async Task<string> SolveWithCapSolver(string publicKey, string pageUrl, Func<bool> cancelled) {
        var createBody = new {
            clientKey = ApiKey,
            task = new {
                type = "FunCaptchaTaskProxyLess",
                websitePublicKey = publicKey,
                websiteURL = pageUrl
            }
        };
        var createResp = await http.PostAsJsonAsync("https://api.capsolver.com/createTask", createBody);
        var createResult = await createResp.Content.ReadFromJsonAsync<JsonDocument>();
        var errorId = createResult.RootElement.GetProperty("errorId").GetInt32();
        if (errorId != 0) {
            var errorDesc = createResult.RootElement.TryGetProperty("errorDescription", out var desc) ? desc.GetString() : "알 수 없는 오류";
            throw new Exception($"CapSolver 오류: {errorDesc}");
        }
        var taskId = createResult.RootElement.GetProperty("taskId").GetString();

        for (int i = 0; i < 120; i++) {
            if (cancelled()) throw new OperationCanceledException();
            await Task.Delay(3000);
            var getBody = new { clientKey = ApiKey, taskId };
            var getResp = await http.PostAsJsonAsync("https://api.capsolver.com/getTaskResult", getBody);
            var getResult = await getResp.Content.ReadFromJsonAsync<JsonDocument>();
            var status = getResult.RootElement.GetProperty("status").GetString();
            if (status == "ready")
                return getResult.RootElement.GetProperty("solution").GetProperty("token").GetString();
            if (status != "processing") {
                var err = getResult.RootElement.TryGetProperty("errorDescription", out var d) ? d.GetString() : status;
                throw new Exception($"CapSolver 실패: {err}");
            }
        }
        throw new TimeoutException("캡차 풀이 시간 초과");
    }

    async Task<string> SolveWith2Captcha(string publicKey, string pageUrl, Func<bool> cancelled) {
        var url = $"https://2captcha.com/in.php?key={ApiKey}&method=funcaptcha&publickey={publicKey}&pageurl={Uri.EscapeDataString(pageUrl)}&json=1";
        var inResp = await http.GetFromJsonAsync<JsonDocument>(url);
        if (inResp.RootElement.GetProperty("status").GetInt32() != 1)
            throw new Exception("2Captcha 요청 실패: " + inResp.RootElement.GetProperty("request").GetString());
        var requestId = inResp.RootElement.GetProperty("request").GetString();

        for (int i = 0; i < 120; i++) {
            if (cancelled()) throw new OperationCanceledException();
            await Task.Delay(5000);
            var resUrl = $"https://2captcha.com/res.php?key={ApiKey}&action=get&id={requestId}&json=1";
            var resResp = await http.GetFromJsonAsync<JsonDocument>(resUrl);
            var status = resResp.RootElement.GetProperty("status").GetInt32();
            var request = resResp.RootElement.GetProperty("request").GetString();
            if (status == 1) return request;
            if (request != "CAPCHA_NOT_READY") throw new Exception($"2Captcha 실패: {request}");
        }
        throw new TimeoutException("캡차 풀이 시간 초과");
    }

    /// <summary>createTask/getTaskResult 패턴 범용 (Capzy, CapMonster 등)</summary>
    async Task<string> SolveGeneric(string baseUrl, string name, string publicKey, string pageUrl, Func<bool> cancelled) {
        var createBody = new {
            clientKey = ApiKey,
            task = new {
                type = "FunCaptchaTaskProxyLess",
                websitePublicKey = publicKey,
                websiteURL = pageUrl
            }
        };
        var createResp = await http.PostAsJsonAsync($"{baseUrl}/createTask", createBody);
        var createResult = await createResp.Content.ReadFromJsonAsync<JsonDocument>();
        if (createResult.RootElement.TryGetProperty("errorId", out var eid) && eid.GetInt32() != 0) {
            var errorDesc = createResult.RootElement.TryGetProperty("errorDescription", out var desc) ? desc.GetString() : "알 수 없는 오류";
            throw new Exception($"{name} 오류: {errorDesc}");
        }
        var taskId = createResult.RootElement.GetProperty("taskId").GetString();

        for (int i = 0; i < 120; i++) {
            if (cancelled()) throw new OperationCanceledException();
            await Task.Delay(3000);
            var getBody = new { clientKey = ApiKey, taskId };
            var getResp = await http.PostAsJsonAsync($"{baseUrl}/getTaskResult", getBody);
            var getResult = await getResp.Content.ReadFromJsonAsync<JsonDocument>();
            var status = getResult.RootElement.GetProperty("status").GetString();
            if (status == "ready")
                return getResult.RootElement.GetProperty("solution").GetProperty("token").GetString();
            if (status != "processing") {
                var err = getResult.RootElement.TryGetProperty("errorDescription", out var d) ? d.GetString() : status;
                throw new Exception($"{name} 실패: {err}");
            }
        }
        throw new TimeoutException("캡차 풀이 시간 초과");
    }
}
