"""Render paired Russian and English help articles without a client-side router."""
from html import escape
import json
from pathlib import Path
from string import Template

SOURCE = Path(__file__).parent / "articles"
ARTICLES = {
    "restore": {
        "ru": (
            "Восстановление покупок",
            "Как вернуть приложение, удалённое из App Store",
            "Как восстановить приложение на iPhone без старого телефона: проверьте покупки Apple ID, найдите нужный App Store ID и узнайте, что делать, если загрузка недоступна.",
            "Вернуть приложение на iPhone через «Перенос» можно при двух условиях. Вы уже получали его с этим Apple Account, и Apple по-прежнему разрешает скачивание. Менять регион на телефоне не требуется.",
            "Восстановление покупок в «Переносе». Пример списка приложений.",
        ),
        "en": (
            "Restore purchases",
            "How to restore an iPhone app missing from the App Store",
            "Restore an app without your old iPhone. Find a past Apple Account purchase by its App Store ID and check what to do if the download is no longer available.",
            "Perenos can restore an iPhone app if you acquired it with your Apple Account and Apple still supplies a download. You do not need to change your iPhone’s region.",
            "The purchase recovery screen in Perenos with sample results.",
        ),
    },
    "ipa": {
        "ru": (
            "Библиотека IPA",
            "Как сохранить IPA и установить его на новый iPhone",
            "Как сохранить свои приложения на компьютере, проверить совместимость с iOS и установить IPA на iPhone без джейлбрейка через «Перенос».",
            "В «Переносе» можно сохранить оригинальное приложение на компьютере, а позже установить его на новый iPhone без джейлбрейка. Нужен пакет с действующей подписью и лицензией вашего Apple Account.",
            "Сохранённые приложения в библиотеке «Переноса». Пример из деморежима.",
        ),
        "en": (
            "IPA library",
            "How to save an IPA and install it on a new iPhone",
            "Use the Perenos library to save your own App Store packages, check iOS requirements and install a saved IPA without a jailbreak.",
            "Perenos lets you save original App Store packages on your computer and install them on a new iPhone later. The IPA needs a valid signature and a license for your Apple Account.",
            "Sample apps saved in the Perenos library.",
        ),
    },
}


def render_articles(output: Path, base: str) -> None:
    template = Template((SOURCE / "template.html").read_text(encoding="utf-8"))
    for slug, translations in ARTICLES.items():
        related = "ipa" if slug == "restore" else "restore"
        for lang, (topic, heading, description, intro, caption) in translations.items():
            en = lang == "en"
            name = "Perenos" if en else "Перенос"
            root = "en/" if en else ""
            page = output / root / slug
            page.mkdir(parents=True, exist_ok=True)
            canonical = f"{base}{root}{slug}/"
            image = base + ("assets/social-en.png" if en else "assets/social.png")
            article = {
                "@context": "https://schema.org", "@type": "TechArticle", "@id": canonical + "#article",
                "url": canonical, "headline": heading, "description": description, "inLanguage": lang,
                "image": image, "isAccessibleForFree": True, "isPartOf": {"@id": base + "#website"},
                "about": {"@type": "SoftwareApplication", "@id": base + "#app", "name": name, "url": base + root},
                "author": {"@type": "Person", "name": "kr0nsch", "url": "https://github.com/kr0nsch"},
            }
            crumbs = {"@context": "https://schema.org", "@type": "BreadcrumbList", "itemListElement": [
                {"@type": "ListItem", "position": 1, "name": name, "item": base + root},
                {"@type": "ListItem", "position": 2, "name": topic, "item": canonical},
            ]}
            result = template.substitute(
                lang=lang, locale="en_US" if en else "ru_RU", name=name, topic=topic,
                title=escape(heading + " — " + name), heading=escape(heading), description=escape(description),
                intro=escape(intro), caption=escape(caption), canonical=canonical, image=image,
                alt="Perenos for iPhone app transfer" if en else "Перенос приложений между iPhone",
                prefix="../../" if en else "../", asset="saved" if slug == "ipa" else "restore",
                suffix="-en" if en else "", ru_url=base + slug + "/", en_url=base + "en/" + slug + "/",
                other=("../../" if en else "../en/") + slug + "/",
                other_lang="ru" if en else "en", other_label="RU" if en else "EN",
                skip="Skip to content" if en else "К содержимому", nav="Breadcrumbs" if en else "Путь по сайту",
                theme="Switch theme" if en else "Сменить тему", download="Download" if en else "Скачать",
                primary_nav="Main navigation" if en else "Основная навигация",
                open_menu="Open menu" if en else "Открыть меню",
                overview="Features" if en else "Возможности", search="App search" if en else "Поиск",
                short_guide="Guide (RU)" if en else "Инструкция", questions="FAQ" if en else "Вопросы",
                guide="Illustrated guide (RU)" if en else "Инструкция со скриншотами",
                source="Source on GitHub" if en else "Исходный код на GitHub",
                release="Latest release" if en else "Последняя версия",
                related=related, more=ARTICLES[related][lang][0],
                article=json.dumps(article, ensure_ascii=False), breadcrumbs=json.dumps(crumbs, ensure_ascii=False),
                body=(SOURCE / f"{slug}.{lang}.html").read_text(encoding="utf-8").strip(),
            )
            (page / "index.html").write_text(result, encoding="utf-8")
