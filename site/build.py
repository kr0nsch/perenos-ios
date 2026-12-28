"""Package the bilingual Perenos website for GitHub Pages using Python's stdlib."""
from __future__ import annotations

import argparse
import hashlib
import re
import xml.etree.ElementTree as ET
from html.parser import HTMLParser
from pathlib import Path
import shutil
from urllib.parse import urlsplit

from articles import render_articles

ROOT = Path(__file__).resolve().parent.parent
SITE = ROOT / "site"
CANONICAL = "https://kr0nsch.github.io/perenos-ios/"


class LocalReferences(HTMLParser):
    def __init__(self):
        super().__init__()
        self.paths: set[str] = set()
        self.ids: set[str] = set()
        self.anchors: set[str] = set()

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if "id" in attrs:
            if attrs["id"] in self.ids:
                raise ValueError(f"Duplicate HTML id: {attrs['id']}")
            self.ids.add(attrs["id"])
        for attr in ("href", "src", "srcset", "data-src", "poster"):
            value = attrs.get(attr, "")
            if not value:
                continue
            if value.startswith("#"):
                if len(value) > 1:
                    self.anchors.add(value[1:])
                continue
            if not urlsplit(value).scheme:
                self.paths.add(value)


def build(output: Path) -> None:
    output = output.resolve()
    artifacts = ROOT / "artifacts"
    if artifacts.resolve() != artifacts or output == artifacts or not output.is_relative_to(artifacts):
        raise ValueError("Output must be strictly inside the repository's artifacts directory")
    if output.exists():
        shutil.rmtree(output)
    output.mkdir(parents=True)
    (output / "en").mkdir()
    (output / "guide").mkdir()
    (output / "catalog").mkdir()
    for name in ("russian-app-catalog.json", "LICENSE"):
        shutil.copy2(ROOT / "catalog" / name, output / "catalog" / name)
    shutil.copy2(ROOT / "THIRD-PARTY-NOTICES.txt", output / "catalog" / "THIRD-PARTY-NOTICES.txt")
    shutil.copy2(SITE / "index.html", output / "index.html")
    shutil.copy2(SITE / "en.html", output / "en" / "index.html")
    shutil.copy2(SITE / "guide.html", output / "guide" / "index.html")
    versions = {}
    for name in ("styles.css", "app.js", "catalog-search.js"):
        shutil.copy2(SITE / name, output / name)
        versions[name] = hashlib.sha256((output / name).read_bytes()).hexdigest()[:12]
    assets = output / "assets"
    assets.mkdir()
    # Build 6 screenshots come from the isolated Avalonia demo, including the guide.
    screenshots = ROOT / "docs" / "screenshots" / "build-6"
    for language, suffix in (("ru", ""), ("en", "-en")):
        for theme in ("light", "dark"):
            source = screenshots / f"{language}-{theme}"
            for name in (
                "apps", "restore", "saved", "start", "library", "apps-size", "preflight", "install-done",
                "search-vk", "search-vk-filter", "search-sber", "search-alfa", "search-tbank",
            ):
                shutil.copy2(source / f"{name}.png", assets / f"{name}{suffix}-{theme}.png")
    guide_assets = assets / "guide"
    guide_assets.mkdir()
    for theme in ("light", "dark"):
        source = screenshots / f"ru-{theme}"
        shutil.copy2(source / "settings.png", assets / f"settings-{theme}.png")
        for name in (
            "devices", "target", "sign-in", "install-progress-06", "restore-all", "restore-choice",
            "restore-install", "restore-done", "save-apps", "save-ready", "save-done",
        ):
            shutil.copy2(source / f"{name}.png", guide_assets / f"{name}-{theme}.png")
    media = ROOT / "docs" / "media" / "build-6"
    for flow in ("demo", "restore", "save"):
        for theme in ("light", "dark"):
            for language, suffix in (("ru-RU", ""), ("en-US", "-en")):
                source = media / f"{flow}-{language.split('-')[0]}-{theme}.gif"
                if not source.is_file():
                    raise FileNotFoundError(f"Missing current demo animation: {source}")
                theme_suffix = "-" + theme if theme == "dark" else ""
                shutil.copy2(source, assets / f"{flow}{suffix}{theme_suffix}.gif")
    for language, suffix in (("ru-RU", ""), ("en-US", "-en")):
        source = media / f"full-{language.split('-')[0]}-light.mp4"
        if not source.is_file():
            raise FileNotFoundError(f"Missing current demo video: {source}")
        shutil.copy2(source, assets / f"full{suffix}.mp4")
    fonts = assets / "fonts"
    fonts.mkdir()
    for name in ("inter-latin.woff2", "inter-cyrillic.woff2", "Inter-OFL.txt"):
        shutil.copy2(SITE / "fonts" / name, fonts / name)
    shutil.copy2(ROOT / "assets" / "logo.png", assets / "logo.png")
    shutil.copy2(SITE / "flow.svg", assets / "flow.svg")
    shutil.copy2(SITE / "social-card.svg", assets / "social-card.svg")
    shutil.copy2(SITE / "social-card.png", assets / "social.png")
    shutil.copy2(SITE / "social-card-en.png", assets / "social-en.png")
    (output / ".nojekyll").write_text("", encoding="utf-8")
    (output / "robots.txt").write_text(f"User-agent: *\nAllow: /\nSitemap: {CANONICAL}sitemap.xml\n", encoding="utf-8")
    shutil.copy2(SITE / "llms.txt", output / "llms.txt")
    render_articles(output, CANONICAL)
    key = (SITE / "indexnow-key.txt").read_text(encoding="utf-8").strip()
    if not re.fullmatch(r"[a-zA-Z0-9-]{8,128}", key):
        raise ValueError("Invalid public IndexNow key")
    (output / f"{key}.txt").write_text(key, encoding="utf-8")

    pages = sorted(path.relative_to(output) for path in output.rglob("index.html"))
    sitemap = ET.Element("urlset", xmlns="http://www.sitemaps.org/schemas/sitemap/0.9")
    for relative in pages:
        url = CANONICAL + relative.as_posix().removesuffix("index.html")
        content = (output / relative).read_text(encoding="utf-8")
        # A returning visitor may still have the previous layout's CSS or scripts cached.
        for name, version in versions.items():
            content = content.replace(f'{name}"', f'{name}?v={version}"')
        (output / relative).write_text(content, encoding="utf-8", newline="\n")
        if content.count('rel="canonical"') != 1 or f'rel="canonical" href="{url}"' not in content:
            raise ValueError(f"Incorrect canonical URL in {relative}: expected {url}")
        ET.SubElement(ET.SubElement(sitemap, "url"), "loc").text = url
    ET.indent(sitemap)
    ET.ElementTree(sitemap).write(output / "sitemap.xml", encoding="utf-8", xml_declaration=True)
    page_ids: dict[Path, set[str]] = {}
    page_refs: dict[Path, LocalReferences] = {}
    for relative in pages:
        references = LocalReferences()
        references.feed((output / relative).read_text(encoding="utf-8"))
        page_refs[relative] = references
        page_ids[relative] = references.ids
    for relative, references in page_refs.items():
        missing = []
        missing_anchors = set(references.anchors - references.ids)
        for ref in references.paths:
            parts = urlsplit(ref)
            target_path = parts.path
            candidate = (output / relative.parent / target_path).resolve()
            if candidate.is_dir():
                candidate = candidate / "index.html"
            if not candidate.is_file():
                missing.append(ref)
            elif parts.fragment:
                target_rel = candidate.relative_to(output)
                if target_rel in page_ids and parts.fragment not in page_ids[target_rel]:
                    missing_anchors.add(ref)
        if missing or missing_anchors:
            raise ValueError(f"Broken references in {relative}: {missing}; anchors: {sorted(missing_anchors)}")
        print(f"Validated {relative}: {len(references.paths)} local references, {len(references.anchors)} anchors")
    total = sum(path.stat().st_size for path in output.rglob("*") if path.is_file())
    print(f"GitHub Pages files: {output} ({total / 1048576:.1f} MiB)")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=ROOT / "artifacts" / "site")
    args = parser.parse_args()
    build(args.output)
