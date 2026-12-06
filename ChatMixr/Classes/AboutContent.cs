using WinUIAppKit.Pages;
using WinUIAppKit.Updates;

namespace ChatMixr.Classes;

/// <summary>
/// What the kit's shared About page shows for ChatMixr (UI-5, BRAND-8), and the one place the
/// repository and the privacy policy are named (BRAND-5): every link is built from these values.
/// </summary>
internal static class AboutContent
{
    /// <summary>The repository's owner (BRAND-4).</summary>
    public const string RepoOwner = "Dynamic-Solutions-Canada";

    /// <summary>The repository name.</summary>
    public const string RepoName = "chatmixr";

    /// <summary>
    /// The product's privacy policy address, following the family's pattern (DOCS-8), registered in
    /// the standards' registry (BRAND-10).
    /// </summary>
    public static readonly Uri PrivacyPolicy = new("https://www.dynamic-solutions.ca/privacy/chatmixr");

    /// <summary>
    /// "Check for updates" (DIST-6): the Store's updates page when packaged, this repo's GitHub Releases
    /// otherwise. It only checks when the user asks.
    /// </summary>
    public static UpdateService Updates { get; } = new(RepoOwner, RepoName);

    /// <summary>Build the page's content; called each time the About page opens.</summary>
    public static AboutInfo Create()
    {
        var (source, support, license) = AboutInfo.GitHubLinks(RepoOwner, RepoName);
        return new AboutInfo
        {
            ProductName = "ChatMixr",
            DescriptionKey = "AppDescription",
            IconPngPath = App.IconPngPath,
            PrivacyPolicy = PrivacyPolicy,
            Updates = Updates,
            SourceCode = source,
            Support = support,
            License = license,

            // The kit's packaging writes the notices into every package (HYG-3); the link opens that copy.
            ThirdPartyNotices = AboutInfo.BundledThirdPartyNotices,
        };
    }
}
