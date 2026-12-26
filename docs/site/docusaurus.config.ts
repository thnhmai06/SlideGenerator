import type { Options, ThemeConfig } from "@docusaurus/preset-classic";
import type { Config } from "@docusaurus/types";
import type { PluginOptions as SearchOptions } from "@easyops-cn/docusaurus-search-local";

const REPOSITORY = "https://github.com/thnhmai06/SlideFiller";

export default {
  title: "SlideFiller",
  tagline: "Create presentations in bulk from templates",
  favicon: "img/logo.svg",
  url: "https://thnhmai06.github.io",
  baseUrl: "/SlideFiller/",
  trailingSlash: true,
  organizationName: "thnhmai06",
  projectName: "SlideFiller",
  future: { faster: true, v4: true },

  onBrokenLinks: "throw",
  onBrokenAnchors: "throw",
  markdown: { format: "md", hooks: { onBrokenMarkdownLinks: "throw", onBrokenMarkdownImages: "throw" } },

  // The app opens this site in its own language: `/` for English and `/vi/` for Vietnamese.
  i18n: {
    defaultLocale: "en",
    locales: ["en", "vi"],
    localeConfigs: { en: { label: "English" }, vi: { label: "Tiếng Việt" } },
  },

  presets: [
    [
      "classic",
      {
        docs: { routeBasePath: "/", sidebarPath: "./sidebars.ts", editUrl: `${REPOSITORY}/edit/main/docs/site/`, editLocalizedFiles: true },
        blog: false,
        pages: false,
        theme: { customCss: "./src/css/custom.css" },
      } satisfies Options,
    ],
  ],
  themes: [
    [
      "@easyops-cn/docusaurus-search-local",
      { hashed: true, language: ["en", "vi"], indexBlog: false, docsRouteBasePath: "/" } satisfies Partial<SearchOptions>,
    ],
  ],

  themeConfig: {
    image: "img/en/new-ready.png",
    colorMode: { respectPrefersColorScheme: true },
    navbar: {
      title: "SlideFiller",
      logo: { alt: "", src: "img/logo.svg" },
      items: [
        { href: `${REPOSITORY}/releases/latest`, label: "Download", position: "right" },
        { href: `${REPOSITORY}/tree/main/docs/dev`, label: "For developers", position: "right" },
        { type: "localeDropdown", position: "right" },
        { href: REPOSITORY, label: "GitHub", position: "right" },
      ],
    },
    footer: {
      links: [
        { label: "Report a bug", href: `${REPOSITORY}/issues` },
        { label: "Changelog", href: `${REPOSITORY}/blob/main/CHANGELOG.md` },
        { label: "Support the project", href: "https://github.com/sponsors/thnhmai06" },
      ],
      copyright: "Copyright © Mai Thành. Apache License 2.0.",
    },
  } satisfies ThemeConfig,
} satisfies Config;
