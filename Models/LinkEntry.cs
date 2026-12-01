namespace FbLinkTool.Models;

public class LinkEntry
{
    public string Slug { get; set; } = "";
    public string TargetUrl { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string ImageUrl { get; set; } = "";
    public string PublicLink { get; set; } = "";
    public DateTime Created { get; set; } = DateTime.Now;
}
