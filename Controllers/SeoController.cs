using System.Text;
using System.Xml.Linq;
using DefterMvc.Services;
using Microsoft.AspNetCore.Mvc;

namespace DefterMvc.Controllers;

public class SeoController : Controller
{
    private readonly IDataStore _store;
    public SeoController(IDataStore store) => _store = store;

    private string BaseUrl => $"{Request.Scheme}://{Request.Host}";
    private string PostUrl(string id) => BaseUrl + Url.Action("Post", "Home", new { id });

    [HttpGet("/robots.txt")]
    public IActionResult Robots() =>
        Content($"User-agent: *\nAllow: /\nDisallow: /Admin\nDisallow: /Account\nSitemap: {BaseUrl}/sitemap.xml\n", "text/plain", Encoding.UTF8);

    [HttpGet("/sitemap.xml")]
    public IActionResult Sitemap()
    {
        XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
        var urls = new List<XElement> { new XElement(ns + "url", new XElement(ns + "loc", BaseUrl + "/")) };
        foreach (var p in _store.GetPosts("published"))
        {
            urls.Add(new XElement(ns + "url",
                new XElement(ns + "loc", PostUrl(p.Id)),
                new XElement(ns + "lastmod", p.CreatedAt.ToString("yyyy-MM-dd"))));
        }
        var doc = new XDocument(new XElement(ns + "urlset", urls));
        return Content("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" + doc, "application/xml", Encoding.UTF8);
    }

    [HttpGet("/rss.xml")]
    public IActionResult Rss()
    {
        var settings = _store.GetSettings();
        var items = _store.GetPosts("published").Take(20).Select(p =>
            new XElement("item",
                new XElement("title", p.Title),
                new XElement("link", PostUrl(p.Id)),
                new XElement("guid", PostUrl(p.Id)),
                new XElement("pubDate", p.CreatedAt.ToUniversalTime().ToString("R")),
                new XElement("description", MarkdownRenderer.Excerpt(p.Body, 300)))).ToList();

        var doc = new XDocument(
            new XElement("rss", new XAttribute("version", "2.0"),
                new XElement("channel",
                    new XElement("title", settings.SiteTitle),
                    new XElement("link", BaseUrl),
                    new XElement("description", settings.Tagline),
                    items)));
        return Content("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" + doc, "application/rss+xml", Encoding.UTF8);
    }
}
