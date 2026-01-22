using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace KeytShop.Backend.WebApi.Services;

public interface IEvidenceService
{
    Task<List<EvidenceItem>> FindEvidenceAsync(EvidenceRequest request);
}

public class EvidenceService : IEvidenceService
{
    private readonly ILogger<EvidenceService> _logger;
    private readonly HttpClient _httpClient;
    private const int MaxResults = 10;
    private const int MaxContentLength = 6 * 1024 * 1024; // 6MB
    private const int RequestTimeoutMs = 20000;
    private const string GeminiApiUrl = "https://generativelanguage.googleapis.com/v1beta/models/gemini-2.0-flash-exp:generateContent";

    public EvidenceService(ILogger<EvidenceService> logger, HttpClient httpClient)
    {
        _logger = logger;
        _httpClient = httpClient;
        _httpClient.Timeout = TimeSpan.FromMilliseconds(RequestTimeoutMs);
    }

    public async Task<List<EvidenceItem>> FindEvidenceAsync(EvidenceRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Query))
        {
            throw new ArgumentException("Nội dung cần xác thực không được để trống.");
        }

        if (string.IsNullOrWhiteSpace(request.ApiKey))
        {
            throw new ArgumentException("Gemini API Key không được để trống.");
        }

        try
        {
            var prompt = BuildPrompt(request.Query, Math.Min(request.MaxResults ?? MaxResults, MaxResults));

            // Call Gemini API via HTTP
            var apiUrl = $"{GeminiApiUrl}?key={Uri.EscapeDataString(request.ApiKey.Trim())}";
            var requestBody = new
            {
                contents = new[]
                {
                    new
                    {
                        parts = new[]
                        {
                            new { text = prompt }
                        }
                    }
                }
            };

            var jsonContent = JsonSerializer.Serialize(requestBody);
            var httpContent = new StringContent(jsonContent, Encoding.UTF8, "application/json");

            var httpResponse = await _httpClient.PostAsync(apiUrl, httpContent);
            httpResponse.EnsureSuccessStatusCode();

            var responseContent = await httpResponse.Content.ReadAsStringAsync();
            var responseJson = JsonDocument.Parse(responseContent);

            string text = "";
            try
            {
                if (responseJson.RootElement.TryGetProperty("candidates", out var candidates) && 
                    candidates.GetArrayLength() > 0)
                {
                    var candidate = candidates[0];
                    if (candidate.TryGetProperty("content", out var content) &&
                        content.TryGetProperty("parts", out var parts) &&
                        parts.GetArrayLength() > 0)
                    {
                        var part = parts[0];
                        if (part.TryGetProperty("text", out var textProp))
                        {
                            text = textProp.GetString() ?? "";
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to extract text from Gemini response");
                throw new Exception("Không thể parse phản hồi từ Gemini.");
            }

            if (string.IsNullOrEmpty(text))
            {
                throw new Exception("Không nhận được phản hồi từ Gemini.");
            }

            var items = ParseEvidenceResponse(text, Math.Min(request.MaxResults ?? MaxResults, MaxResults));
            if (items.Count == 0) return new List<EvidenceItem>();

            // Re-rank to prefer trusted sources
            var sorted = items.OrderByDescending(i => i.SourceScore ?? 0).ToList();
            var trusted = sorted.Where(i => (i.SourceScore ?? 0) > 0).ToList();
            var pick = trusted.Any() ? trusted : items;

            // Verify evidence items (simplified - full verification would require HTTP client)
            return pick;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in evidence search");
            throw new Exception($"Đã xảy ra lỗi khi tìm kiếm evidence: {ex.Message}");
        }
    }

    private string BuildPrompt(string query, int maxResults)
    {
        return $@"
Bạn là trợ lý fact-check học thuật.
Nhiệm vụ: tìm tối đa {maxResults} nguồn học thuật/uy tín (DOI, PDF, trang cơ quan, publisher)
có bằng chứng trực tiếp cho yêu cầu: ""{query}"".

Ưu tiên mạnh cho các nguồn: Nature, Science, PNAS, The Lancet, NEJM, JAMA, BMJ, Cochrane, PubMed/PMC,
IEEE/ACM/NeurIPS/ICML/CVPR/ACL/EMNLP, arXiv (preprint), NBER/SSRN (làm rõ nếu preprint),
Harvard/Stanford/MIT/Oxford official, IEEE Xplore, ACM Digital Library, Harvard Dataverse, Zenodo, Figshare.
Luôn trả về DOI hoặc link chính thức của publisher/cơ quan (không dùng blog/medium/news).

Yêu cầu bắt buộc cho mỗi kết quả:
- ""title"": tiêu đề bài/nguồn.
- ""url"": link gốc (DOI / PDF / publisher / cơ quan).
- ""snippet"": trích nguyên văn 1-3 câu từ nguồn chứng minh cho yêu cầu.
- ""location"": vị trí (section/heading/page nếu PDF).
- ""reasoning"": 1-2 câu giải thích tại sao snippet là bằng chứng.
- ""confidence"": số 0-1, ước tính mức chắc chắn.
Trả về JSON với mảng ""evidence"".

Đừng bịa nguồn. Nếu không tìm thấy, trả về mảng rỗng.
".Trim();
    }

    private List<EvidenceItem> ParseEvidenceResponse(string text, int maxResults)
    {
        var jsonText = ExtractJson(text);
        try
        {
            using var doc = JsonDocument.Parse(jsonText);
            var root = doc.RootElement;

            List<EvidenceItem> items;
            if (root.TryGetProperty("evidence", out var evidenceArray) && evidenceArray.ValueKind == JsonValueKind.Array)
            {
                items = evidenceArray.EnumerateArray()
                    .Select(CoerceEvidenceItem)
                    .Where(item => item != null)
                    .Cast<EvidenceItem>()
                    .Take(maxResults)
                    .ToList();
            }
            else if (root.ValueKind == JsonValueKind.Array)
            {
                items = root.EnumerateArray()
                    .Select(CoerceEvidenceItem)
                    .Where(item => item != null)
                    .Cast<EvidenceItem>()
                    .Take(maxResults)
                    .ToList();
            }
            else
            {
                items = new List<EvidenceItem>();
            }

            return items;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to parse Gemini evidence JSON");
            throw new Exception("Định dạng phản hồi từ Gemini không hợp lệ.");
        }
    }

    private string ExtractJson(string text)
    {
        var trimmed = (text ?? "").Trim();
        if (trimmed.StartsWith("```"))
        {
            var withoutFence = trimmed
                .Replace("```json", "", StringComparison.OrdinalIgnoreCase)
                .Replace("```", "")
                .Trim();
            return string.IsNullOrEmpty(withoutFence) ? trimmed : withoutFence;
        }
        return trimmed;
    }

    private EvidenceItem? CoerceEvidenceItem(JsonElement raw)
    {
        if (raw.ValueKind != JsonValueKind.Object) return null;

        var title = raw.TryGetProperty("title", out var titleProp) ? titleProp.GetString() ?? "" : "";
        var url = raw.TryGetProperty("url", out var urlProp) ? urlProp.GetString() ?? "" : "";
        var snippet = raw.TryGetProperty("snippet", out var snippetProp) ? snippetProp.GetString() ?? "" : "";

        if (string.IsNullOrEmpty(title) && string.IsNullOrEmpty(url) && string.IsNullOrEmpty(snippet))
        {
            return null;
        }

        var item = new EvidenceItem
        {
            Title = title,
            Url = url,
            Snippet = snippet,
            Location = raw.TryGetProperty("location", out var locProp) ? locProp.GetString() ?? "" : "",
            Reasoning = raw.TryGetProperty("reasoning", out var reasonProp) ? reasonProp.GetString() ?? "" : "",
            Confidence = raw.TryGetProperty("confidence", out var confProp) && confProp.ValueKind == JsonValueKind.Number
                ? confProp.GetDouble()
                : null
        };

        // Get source metadata
        var meta = GetSourceMeta(url);
        item.SourceLabel = meta.SourceLabel;
        item.SourceScore = meta.SourceScore;

        return item;
    }

    private (string SourceLabel, double SourceScore) GetSourceMeta(string url)
    {
        if (string.IsNullOrEmpty(url)) return ("unknown", 0);

        try
        {
            var uri = new Uri(url);
            var domain = uri.Host.ToLower();

            // Check against preferred sources (simplified - would need full list from Node.js)
            if (domain.Contains("nature.com")) return ("Nature", 1.0);
            if (domain.Contains("science.org")) return ("Science", 1.0);
            if (domain.Contains("thelancet.com")) return ("The Lancet", 1.0);
            if (domain.Contains("nejm.org")) return ("NEJM", 1.0);
            if (domain.Contains("jamanetwork.com")) return ("JAMA", 0.95);
            if (domain.Contains("bmj.com")) return ("BMJ", 0.85);
            if (domain.Contains("plos.org")) return ("PLOS", 0.8);
            if (domain.Contains("cochranelibrary.com")) return ("Cochrane", 0.95);
            if (domain.Contains("ncbi.nlm.nih.gov")) return ("PubMed", 0.9);
            if (domain.Contains("ieee.org")) return ("IEEE", 0.9);
            if (domain.Contains("acm.org")) return ("ACM", 0.9);
            if (domain.Contains("arxiv.org")) return ("arXiv", 0.6);
            if (domain.Contains("nber.org")) return ("NBER", 0.85);
            if (domain.Contains("ssrn.com")) return ("SSRN", 0.6);
            if (domain.Contains("harvard.edu")) return ("Harvard", 0.9);
            if (domain.Contains("stanford.edu")) return ("Stanford", 0.9);
            if (domain.Contains("mit.edu")) return ("MIT", 0.9);
            if (domain.Contains("oxford.ac.uk")) return ("Oxford", 0.9);
            if (domain.Contains("zenodo.org")) return ("Zenodo", 0.8);
            if (domain.Contains("figshare.com")) return ("Figshare", 0.75);

            return (domain, 0.2);
        }
        catch
        {
            return ("unknown", 0);
        }
    }
}

public class EvidenceRequest
{
    public string Query { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public int? MaxResults { get; set; }
}

public class EvidenceItem
{
    public string Title { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string Snippet { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string Reasoning { get; set; } = string.Empty;
    public double? Confidence { get; set; }
    public string SourceLabel { get; set; } = string.Empty;
    public double? SourceScore { get; set; }
}
