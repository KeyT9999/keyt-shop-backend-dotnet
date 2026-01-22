namespace KeytShop.Backend.WebApi.DTOs;

public class EvidenceSearchRequest
{
    public string Query { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public int? MaxResults { get; set; }
}

public class EvidenceSearchResponse
{
    public bool Success { get; set; }
    public List<EvidenceItemDto> Evidence { get; set; } = new();
}

public class EvidenceItemDto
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
