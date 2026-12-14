"""Build the web, print and EPUB editions from the reviewed Markdown."""
from argparse import ArgumentParser
from base64 import b64encode
from datetime import datetime, timezone
from html import escape, unescape
from pathlib import Path
import re
import shutil
import subprocess
from tempfile import TemporaryDirectory
from urllib.parse import quote, urlsplit, unquote
from uuid import NAMESPACE_URL, uuid5
from xml.etree import ElementTree as ET
from zipfile import ZIP_DEFLATED, ZIP_STORED, ZipFile

from markdown_it import MarkdownIt


ROOT = Path(__file__).resolve().parents[1]
TITLE = "Architecting Modern .NET Applications"
SUBTITLE = "Vertical Slices, Event-Driven Architecture and AI Agents"
REPOSITORY = "https://github.com/thomas-tran/modern-dotnet-architecture"
NAME = "architecting-modern-dotnet-applications"
MD = MarkdownIt("commonmark", {"html": False, "xhtmlOut": True}).enable("table")
EDITORIAL_FILES = {
    "plan.md", "roadmap.md", "book/plan.md", "book/proposal.md",
    "book/editorial-review.md", "book/exemplar-review.md", "publishing/readme.md",
    "book/chapter-journey-review.md", "book/second-developmental-review.md",
    "book/whole-book-review.md", "book/first-reader-review.md",
    "book/dotnet-examples-plan.md",
}


def editorial_file(path):
    path = path.lower()
    return (
        path in EDITORIAL_FILES
        or path.startswith("book/working-notes/")
        or any(path.endswith("/" + resource) for resource in EDITORIAL_FILES)
        or "/book/working-notes/" in path
    )


def source(relative):
    return (ROOT / relative).read_text(encoding="utf-8")


def get_sections():
    contents = source("book/CONTENTS.md")
    parts = []
    chapters = []
    for line in contents.splitlines():
        if line.startswith("## Part "):
            parts.append((line[3:], []))
        row = re.match(r"\| (\d+) \| \[([^]]+)\]\((chapters/[^)]+)\)", line)
        if row:
            number, title, path = row.groups()
            chapter = (f"chapter-{int(number):02}", f"book/{path}", f"{number}. {title}")
            chapters.append(chapter)
            parts[-1][1].append(chapter)
    assert len(parts) == 8 and len(chapters) == 40
    front = [("introduction", "book/INTRODUCTION.md", "Introduction")]
    back = [
        ("reading-guide", "book/READING-GUIDE.md", "Diagram and example conventions"),
        ("glossary", "book/GLOSSARY.md", "Glossary"),
        ("reference-architecture", "book/REFERENCE-ARCHITECTURE.md", "ServiceMind reference architecture"),
        ("eligibility-lab", "guide/01-onboarding-eligibility.md", "Run the eligibility lab"),
        ("edition-notes", "book/EDITION-NOTES.md", "Companion exercises and design decisions"),
    ]
    return parts, chapters, front, back


def run_chrome(chrome, args, profile):
    return subprocess.run(
        [str(chrome), "--headless", "--disable-gpu", "--disable-background-networking",
         "--no-first-run", f"--user-data-dir={profile}", *args],
        check=True, capture_output=True, encoding="utf-8", errors="replace", timeout=180,
        creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0),
    ).stdout


def figures_for(sections, chrome, mermaid, work):
    figures = {}
    for key, relative, _ in sections:
        for index, match in enumerate(re.finditer(r"^```mermaid\n(.*?)^```\n(?:\n\*([^\n]+)\*\n)?",
                                                  source(relative), re.M | re.S), 1):
            diagram, caption = match.groups()
            figures[f"{key}-{index}"] = (diagram, caption or "ServiceMind reference architecture figure.")
    shutil.copyfile(mermaid, work / "mermaid.js")
    instructions = """
<script src="mermaid.js"></script><script>
mermaid.initialize({startOnLoad:false, securityLevel:'strict', theme:'base', htmlLabels:false,
  themeVariables:{fontFamily:'Arial', primaryColor:'#eaf2f5', primaryTextColor:'#15313d',
  primaryBorderColor:'#496a77', lineColor:'#345660', secondaryColor:'#f4eee0',
  actorBkg:'#eaf2f5', actorBorder:'#496a77', actorTextColor:'#15313d',
  noteBkgColor:'#f4eee0', noteTextColor:'#15313d'},
  flowchart:{htmlLabels:false}, sequence:{mirrorActors:false, wrap:true, width:110, actorMargin:30}});
mermaid.run({querySelector:'.mermaid'}).then(() => {
  const proof = document.createElement('pre');
  proof.id = 'svg-results';
  proof.textContent = JSON.stringify([...document.querySelectorAll('.mermaid svg')].map(svg => {
    svg.removeAttribute('style');
    svg.removeAttribute('aria-roledescription');
    svg.setAttribute('xmlns','http://www.w3.org/2000/svg');
    if (svg.classList.contains('erDiagram')) {
      svg.querySelectorAll('.edgeLabel rect.background').forEach(label => {
        label.style.fill = '#ffffff';
      });
      svg.querySelectorAll('.edgeLabel text').forEach(label => {
        label.style.fill = '#15313d';
      });
    }
    return new XMLSerializer().serializeToString(svg);
  }));
  document.body.replaceChildren(proof);
}).catch(error => { document.body.dataset.error = String(error); });
</script>
"""
    import json
    page = work / "render.html"
    page.write_text('<!doctype html><meta charset="utf-8">' + "".join(
        '<pre class="mermaid">' + escape(diagram) + '</pre>' for diagram, _ in figures.values()
    ) + instructions, encoding="utf-8")
    dom = run_chrome(chrome, ["--allow-file-access-from-files", "--virtual-time-budget=60000",
                             "--dump-dom", page.as_uri()], work / "figure-profile")
    result = re.search(r'<pre id="svg-results">(.*?)</pre>', dom, re.S)
    if not result:
        raise ValueError("Mermaid did not finish rendering the edition figures")
    rendered = json.loads(unescape(result[1]))
    if len(rendered) != len(figures):
        raise ValueError(f"Rendered {len(rendered)} of {len(figures)} figures")
    assets = {}
    for (name, (_, caption)), svg in zip(figures.items(), rendered):
        element = ET.fromstring(svg)
        if not element.get("viewBox"):
            raise ValueError(f"Missing SVG dimensions in {name}")
        description = element.findtext("{http://www.w3.org/2000/svg}desc", "").strip()
        if not description or description == caption:
            raise ValueError(f"Missing distinct diagram description in {name}")
        assets[name] = (svg, caption, description)
    return assets


def rewrite_links(tokens, relative, keys, medium, source_ref):
    for token in tokens:
        if token.type == "link_open":
            href = token.attrGet("href")
            url = urlsplit(href)
            if href.startswith(REPOSITORY + "/") and editorial_file(unquote(url.path)):
                raise ValueError(f"Editorial link in {relative}: {href}")
            if not url.scheme and not url.netloc and url.path:
                path = (ROOT / relative).parent / unquote(url.path)
                target = path.resolve().relative_to(ROOT).as_posix()
                if editorial_file(target):
                    raise ValueError(f"Editorial link in {relative}: {href}")
                if not path.is_file():
                    raise ValueError(f"Missing link in {relative}: {href}")
                if target == "book/CONTENTS.md":
                    new = "#contents" if medium == "web" else "nav.xhtml#contents"
                elif target in keys:
                    new = f"#{keys[target]}" if medium == "web" else f"{keys[target]}.xhtml"
                else:
                    new = f"{REPOSITORY}/blob/{quote(source_ref, safe='/')}/{quote(target, safe='/')}"
                    if url.fragment:
                        new += "#" + url.fragment
                token.attrSet("href", new)
        if token.children:
            rewrite_links(token.children, relative, keys, medium, source_ref)


def render_section(section, keys, figures, medium, source_ref, part_title=None):
    key, relative, title = section
    manuscript = source(relative)
    count = 0

    def figure(match):
        nonlocal count
        count += 1
        return f"\n\nEDITIONFIGUREPLACEHOLDER{count}\n\n"

    manuscript = re.sub(r"^```mermaid\n(.*?)^```\n(?:\n\*([^\n]+)\*\n)?", figure, manuscript, flags=re.M | re.S)
    env = {}
    tokens = MD.parse(manuscript, env)
    rewrite_links(tokens, relative, keys, medium, source_ref)
    html = MD.renderer.render(tokens, MD.options, env)
    html = re.sub(r'<p>(?=<a href="[^"]+">Book contents</a>)', '<p class="chapter-navigation">', html)
    for index in range(1, count + 1):
        name = f"{key}-{index}"
        svg, caption, description = figures[name]
        if medium == "web":
            encoded = b64encode(svg.encode("utf-8")).decode("ascii")
            address = "data:image/svg+xml;base64," + encoded
        else:
            address = f"figures/{name}.svg"
        block = (f'<figure role="group"><img src="{address}" alt="{escape(description, quote=True)}" />'
                 f'<figcaption>{escape(caption)}</figcaption></figure>')
        html = html.replace(f"<p>EDITIONFIGUREPLACEHOLDER{index}</p>", block, 1)
    assert "EDITIONFIGUREPLACEHOLDER" not in html
    part_label = f'<p class="part-label">{escape(part_title)}</p>' if part_title else ""
    return (f'<section class="reading-section" id="{key}" aria-label="{escape(title, quote=True)}">'
            f'{part_label}{html}</section>')


def navigation(parts, front, back, medium):
    def links(items):
        return "".join(
            f'<li><a href="{("#" + key) if medium == "web" else (key + ".xhtml")}">{escape(title)}</a></li>'
            for key, _, title in items
        )
    groups = links(front)
    for title, chapters in parts:
        groups += f"<li><span>{escape(title)}</span><ol>{links(chapters)}</ol></li>"
    groups += links(back)
    attributes = ' epub:type="toc"' if medium == "epub" else ' aria-labelledby="contents-heading"'
    return f'<nav id="contents"{attributes}><h1 id="contents-heading">Contents</h1><ol>{groups}</ol></nav>'


def xhtml(title, body):
    return ('<?xml version="1.0" encoding="utf-8"?>\n<!DOCTYPE html>\n'
            '<html xmlns="http://www.w3.org/1999/xhtml" xmlns:epub="http://www.idpf.org/2007/ops" '
            'lang="en-AU" xml:lang="en-AU"><head><meta charset="utf-8" />'
            f'<title>{escape(title)}</title><link rel="stylesheet" href="book.css" />'
            f'</head><body>{body}</body></html>')


def write_epub(path, sections, nav, cover, figures, css, author, edition, modified):
    container = ('<?xml version="1.0"?>'
                 '<container version="1.0" xmlns="urn:oasis:names:tc:opendocument:xmlns:container">'
                 '<rootfiles><rootfile full-path="EPUB/package.opf" '
                 'media-type="application/oebps-package+xml"/></rootfiles></container>')
    identifier = uuid5(NAMESPACE_URL, f"{REPOSITORY}/{edition}")
    metadata = (f'<dc:identifier id="book-id">urn:uuid:{identifier}</dc:identifier>'
                f'<dc:title>{escape(TITLE)}</dc:title><dc:creator>{escape(author)}</dc:creator>'
                f'<dc:language>en-AU</dc:language><meta property="dcterms:modified">{modified}</meta>')
    items = [('cover', 'cover.xhtml', 'application/xhtml+xml', ''),
             ('nav', 'nav.xhtml', 'application/xhtml+xml', ' properties="nav"'),
             ('stylesheet', 'book.css', 'text/css', '')]
    items += [(key, f"{key}.xhtml", "application/xhtml+xml", "") for key, _, _ in sections]
    items += [(f"figure-{i}", f"figures/{name}.svg", "image/svg+xml", "")
              for i, name in enumerate(figures)]
    manifest = "".join(f'<item id="{key}" href="{href}" media-type="{kind}"{props}/>'
                       for key, href, kind, props in items)
    spine = "".join(f'<itemref idref="{key}"/>' for key in ["cover", "nav", *[s[0] for s in sections]])
    package = ('<?xml version="1.0" encoding="utf-8"?>'
               '<package xmlns="http://www.idpf.org/2007/opf" version="3.0" unique-identifier="book-id">'
               f'<metadata xmlns:dc="http://purl.org/dc/elements/1.1/">{metadata}</metadata>'
               f'<manifest>{manifest}</manifest><spine>{spine}</spine></package>')
    files = {"META-INF/container.xml": container, "EPUB/package.opf": package,
             "EPUB/cover.xhtml": xhtml(TITLE, cover), "EPUB/nav.xhtml": xhtml("Contents", nav),
             "EPUB/book.css": css}
    files.update({f"EPUB/{key}.xhtml": xhtml(title, body) for key, title, body in sections})
    files.update({f"EPUB/figures/{name}.svg": svg for name, (svg, _, _) in figures.items()})
    for name, contents in files.items():
        if name.endswith((".xhtml", ".opf", ".svg", ".xml")):
            ET.fromstring(contents)
    with ZipFile(path, "w", ZIP_DEFLATED) as archive:
        archive.writestr("mimetype", "application/epub+zip", ZIP_STORED)
        for name, contents in files.items():
            archive.writestr(name, contents)


def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("--chrome", required=True, type=Path)
    parser.add_argument("--mermaid", required=True, type=Path, help="Path to mermaid/dist/mermaid.min.js")
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--author", required=True)
    parser.add_argument("--edition", default="", help="Optional public edition label")
    parser.add_argument("--source-ref", default="main")
    args = parser.parse_args()
    out = args.output.resolve()
    out.mkdir(parents=True, exist_ok=True)
    parts, chapters, front, back = get_sections()
    sections = front + chapters + back
    part_titles = {group[0][0]: title for title, group in parts}
    keys = {relative: key for key, relative, _ in sections}
    css = (Path(__file__).parent / "book.css").read_text(encoding="utf-8")
    edition_label = f'<p class="edition">{escape(args.edition)}</p>' if args.edition else ""
    cover = (f'<header class="cover">{edition_label}<h1>{TITLE}</h1>'
             f'<p class="subtitle">{SUBTITLE}</p><p class="byline">{escape(args.author)}</p></header>')
    with TemporaryDirectory(prefix="servicemind-edition-") as directory:
        work = Path(directory)
        figures = figures_for(sections, args.chrome.resolve(), args.mermaid.resolve(), work)
        web = cover + navigation(parts, front, back, "web")
        web += "".join(
            render_section(section, keys, figures, "web", args.source_ref, part_titles.get(section[0]))
            for section in sections
        )
        page = out / f"{NAME}.html"
        page.write_text('<!doctype html><html lang="en-AU"><head><meta charset="utf-8">'
                        '<meta name="viewport" content="width=device-width, initial-scale=1">'
                        f'<title>{TITLE}</title><style>{css}</style></head><body>'
                        f'<main id="book">{web}</main></body></html>', encoding="utf-8")
        epub = [
            (section[0], section[2],
             render_section(section, keys, figures, "epub", args.source_ref, part_titles.get(section[0])))
            for section in sections
        ]
        modified = datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")
        write_epub(out / f"{NAME}.epub", epub, navigation(parts, front, back, "epub"),
                   cover, figures, css.split("@page", 1)[0], args.author, args.edition, modified)
        pdf = out / f"{NAME}.pdf"
        run_chrome(args.chrome.resolve(), ["--no-pdf-header-footer", "--generate-pdf-document-outline",
                                          f"--print-to-pdf={pdf}", page.as_uri()], work / "pdf-profile")
        if not pdf.is_file() or pdf.stat().st_size == 0:
            raise ValueError("Chrome did not produce the PDF")
    print(f"Built three formats for {len(chapters)} chapters and {len(figures)} figures in {out}")


if __name__ == "__main__":
    main()
