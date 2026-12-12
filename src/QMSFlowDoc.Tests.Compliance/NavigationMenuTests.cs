using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using QMSFlowDoc.Web.Components.Layout;

namespace QMSFlowDoc.Tests.Compliance;

public sealed class NavigationMenuTests
{
    [Theory]
    [InlineData("improvement", "improvement")]
    [InlineData("improvement/", "improvement")]
    [InlineData("improvement?tab=risks", "improvement")]
    [InlineData("improvement/processes", "improvement")]
    [InlineData("improvement/suppliers", "improvement")]
    [InlineData("improvement/operational-metrics", "improvement")]
    [InlineData("improvement/indicator-concordance", "improvement")]
    [InlineData("iqc/sessions", "iqc")]
    [InlineData("eqa/indicators", "eqa")]
    [InlineData("eqa/coverage", "eqa")]
    [InlineData("eqa/round-reviews", "eqa")]
    [InlineData("quality/capa-plans", "quality")]
    [InlineData("quality/capa-followup", "quality")]
    [InlineData("improvement/processes?map=qa", "improvement")]
    [InlineData("improvement/impartiality", "improvement")]
    [InlineData("improvement/impartiality/", "improvement")]
    [InlineData("improvement/impartiality?case=qa", "improvement")]
    [InlineData("staff/organization", "staff")]
    [InlineData("secondary-use", "secondary-use")]
    [InlineData("documents/controlled-copies", "documents")]
    [InlineData("documents/reviews", "documents")]
    [InlineData("documents/readings", "documents")]
    [InlineData("documents/publications", "documents")]
    [InlineData("documents/external", "documents")]
    [InlineData("documents/retention", "documents")]
    public async Task CurrentPageHighlightsOnlyItsMenuEntry(string path, string expectedHref)
    {
        var services = new ServiceCollection(); services.AddLogging();
        services.AddSingleton<NavigationManager>(new TestNavigationManager(path));
        await using var provider = services.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());
        var html = await renderer.Dispatcher.InvokeAsync(async () => (await renderer.RenderComponentAsync<NavMenu>()).ToHtmlString());
        AssertActiveLink(html, expectedHref);
    }

    [Theory]
    [InlineData("improvement", "improvement/impartiality", "improvement")]
    [InlineData("improvement/impartiality", "improvement/processes", "improvement")]
    public async Task ClickingBetweenSectionsUpdatesTheActiveMenu(string initial, string target, string expectedHref)
    {
        var navigation = new TestNavigationManager(initial); var services = new ServiceCollection(); services.AddLogging();
        services.AddSingleton<NavigationManager>(navigation);
        await using var provider = services.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, provider.GetRequiredService<ILoggerFactory>());
        var root = await renderer.Dispatcher.InvokeAsync(() => renderer.RenderComponentAsync<NavMenu>());
        await renderer.Dispatcher.InvokeAsync(() => navigation.GoTo(target));
        AssertActiveLink(await renderer.Dispatcher.InvokeAsync(root.ToHtmlString), expectedHref);
    }

    private static void AssertActiveLink(string html, string expectedHref)
    {
        Assert.DoesNotContain("href=\"improvement/impartiality\"", html);
        var activeLinks = Regex.Matches(html, "<a\\b[^>]*>")
            .Select(m => m.Value)
            .Where(tag => Regex.Match(tag, "\\bclass=\"([^\"]*)\"").Groups[1].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains("active"))
            .Select(tag => Regex.Match(tag, "\\bhref=\"([^\"]*)\"").Groups[1].Value).ToList();
        Assert.Equal(expectedHref, Assert.Single(activeLinks));
    }

    private sealed class TestNavigationManager : NavigationManager
    {
        public TestNavigationManager(string path) => Initialize("https://localhost:7130/", "https://localhost:7130/" + path);
        public void GoTo(string path) { Uri = ToAbsoluteUri(path).AbsoluteUri; NotifyLocationChanged(false); }
    }
}
