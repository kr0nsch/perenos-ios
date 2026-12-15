"""Package the bilingual Perenos website for GitHub Pages using Python's stdlib."""
from __future__ import annotations

import argparse
import json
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
    for name in ("styles.css", "app.js"):
        shutil.copy2(SITE / name, output / name)
    donors_source = SITE / "donors.json"
    if donors_source.is_file():
        donors = json.loads(donors_source.read_text(encoding="utf-8"))
        if donors.get("schemaVersion") != 1 or not isinstance(donors.get("donors"), list):
            raise ValueError("Invalid site/donors.json")
        shutil.copy2(donors_source, output / "donors.json")
    else:
        (output / "donors.json").write_text(
            '{"schemaVersion":1,"lastDonationId":0,"lastDonationAt":null,'
            '"summary":{"donors":0,"donations":0,"totalsByCurrency":{}},"donors":[]}\n',
            encoding="utf-8")
    assets = output / "assets"
    assets.mkdir()
    for name in ("apps", "restore", "saved"):
        for language, suffix in (("ru-RU", ""), ("en-US", "-en")):
            for theme in ("light", "dark"):
                source = ROOT / "docs" / "screenshots" / "avalonia" / f"{name}-{language}-{theme.capitalize()}.png"
                if not source.is_file():
                    raise FileNotFoundError(f"Missing current Avalonia screenshot: {source}")
                shutil.copy2(source, assets / f"{name}{suffix}-{theme}.png")
    for language, suffix in (("ru-RU", ""), ("en-US", "-en")):
        for theme in ("light", "dark"):
            source = ROOT / "docs" / "screenshots" / "real" / f"real-apps-{language}-{theme.capitalize()}.png"
            if not source.is_file():
                raise FileNotFoundError(f"Missing real-device screenshot: {source}")
            shutil.copy2(source, assets / f"real-apps{suffix}-{theme}.png")
    for theme in ("light", "dark"):
        for src_dir, src_prefix, dst_prefix in (
            (ROOT / "docs" / "screenshots" / "real", "real-start-ru-RU", "real-start"),
            (ROOT / "docs" / "screenshots" / "avalonia", "settings-ru-RU", "settings"),
            (ROOT / "docs" / "screenshots" / "avalonia", "library-ru-RU", "library"),
        ):
            source = src_dir / f"{src_prefix}-{theme.capitalize()}.png"
            if not source.is_file():
                raise FileNotFoundError(f"Missing screenshot: {source}")
            shutil.copy2(source, assets / f"{dst_prefix}-{theme}.png")
    guide_assets = assets / "guide"
    guide_assets.mkdir()
    for real_name in ("real-search-vk", "real-search-instagram", "real-search-chatgpt"):
        source = ROOT / "docs" / "screenshots" / "real" / f"{real_name}-ru-RU-Light.png"
        if not source.is_file():
            raise FileNotFoundError(f"Missing real search screenshot: {source}")
        shutil.copy2(source, guide_assets / f"{real_name}.png")
    for step_name in (
        "1-connect", "3-target", "4-sign-in", "5-ready", "6-installing", "7-done",
        "restore-1-apps", "restore-3-selected", "restore-4-install", "restore-5-done",
        "save-1-apps", "save-2-ready", "save-3-done",
    ):
        for theme in ("light", "dark"):
            source = ROOT / "docs" / "screenshots" / f"ru-{theme}" / f"{step_name}.png"
            if not source.is_file():
                raise FileNotFoundError(f"Missing guide step screenshot: {source}")
            shutil.copy2(source, guide_assets / f"{step_name}-{theme}.png")
    for flow in ("demo", "restore", "save"):
        for theme in ("light", "dark"):
            for language, suffix in (("ru-RU", ""), ("en-US", "-en")):
                source = ROOT / "docs" / "media" / f"{flow}-{language.split('-')[0]}-{theme}.gif"
                if not source.is_file():
                    raise FileNotFoundError(f"Missing current demo animation: {source}")
                theme_suffix = "-" + theme if theme == "dark" else ""
                shutil.copy2(source, assets / f"{flow}{suffix}{theme_suffix}.gif")
    for language, suffix in (("ru-RU", ""), ("en-US", "-en")):
        source = ROOT / "docs" / "media" / f"full-{language.split('-')[0]}-light.mp4"
        if not source.is_file():
            raise FileNotFoundError(f"Missing current demo video: {source}")
        shutil.copy2(source, assets / f"full{suffix}.mp4")
    fonts = assets / "fonts"
    fonts.mkdir()
    for source in sorted((SITE / "fonts").iterdir()):
        if source.is_file():
            shutil.copy2(source, fonts / source.name)
    shutil.copy2(ROOT / "assets" / "logo.png", assets / "logo.png")
    shutil.copy2(SITE / "social-card.svg", assets / "social-card.svg")
    shutil.copy2(SITE / "social-card.png", assets / "social.png")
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
