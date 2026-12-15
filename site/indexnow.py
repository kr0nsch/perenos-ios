"""Prepare the public URL list before Pages deployment. No submission on build."""
import json
from pathlib import Path
from urllib.error import HTTPError, URLError
from urllib.parse import urlsplit
from urllib.request import urlopen

from build import CANONICAL, ROOT, SITE


def changed_urls(output: Path) -> list[str]:
    urls = []
    for path in sorted(output.rglob("index.html")):
        url = CANONICAL + path.relative_to(output).as_posix().removesuffix("index.html")
        try:
            with urlopen(url, timeout=8) as response:
                if response.read() == path.read_bytes():
                    continue
        except HTTPError as error:
            if error.code != 404:
                raise
        urls.append(url)
    return urls


if __name__ == "__main__":
    try:
        urls = changed_urls(ROOT / "artifacts" / "site")
    except (URLError, TimeoutError) as error:
        raise SystemExit(f"Could not compare the published pages: {error}") from error
    if urls:
        key = (SITE / "indexnow-key.txt").read_text(encoding="utf-8").strip()
        print(json.dumps({"host": urlsplit(CANONICAL).hostname, "key": key,
                          "keyLocation": f"{CANONICAL}{key}.txt", "urlList": urls}))
