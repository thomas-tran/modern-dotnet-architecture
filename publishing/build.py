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
from pygments import highlight as pygments_highlight
from pygments.formatters import HtmlFormatter
from pygments.lexers import get_lexer_by_name
from pygments.util import ClassNotFound


ROOT = Path(__file__).resolve().parents[1]
TITLE = "Architecting Modern .NET Applications"
SUBTITLE = "Vertical Slices, Event-Driven Architecture and AI Agents"
REPOSITORY = "https://github.com/thomas-tran/modern-dotnet-architecture"
NAME = "architecting-modern-dotnet-applications"


def highlight_listing(code, language, _attributes):
    """Return highlighted spans for a fenced block, or an empty string to keep it plain."""
    if language in ("", "text", "mermaid"):
        return ""
    try:
        lexer = get_lexer_by_name(language, stripnl=False, ensurenl=False)
    except ClassNotFound:
        return ""
    return pygments_highlight(code, lexer, HtmlFormatter(nowrap=True))


# Typographic quotes in prose only: code spans and listings keep the characters a reader types.
# The dash and symbol replacements stay off, so "--" never becomes a dash.
MD = MarkdownIt("commonmark", {"html": False, "xhtmlOut": True, "typographer": True,
                               "highlight": highlight_listing}).enable(["table", "smartquotes"])
# Labelled paragraphs that the stylesheet sets apart from the running text.
CALLOUTS = {"Companion lab": "lab-link", "Alternatives": "alternatives",
            "Recommendation": "recommendation", "Worked decision": "recommendation"}
EDITORIAL_FILES = {
    "roadmap.md", "book/plan.md", "book/proposal.md",
    "book/chapter-journey-review.md", "book/reference-book-review.md",
    "publishing/readme.md", "publishing/diagrams.md",
    "docs/servicemind/application-design.md", "docs/servicemind/implementation-plan.md",
}


def editorial_file(path):
    path = path.lower()
    return path in EDITORIAL_FILES or any(path.endswith("/" + resource) for resource in EDITORIAL_FILES)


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
    assert len(parts) == 8 and len(chapters) == 38
    front = [("introduction", "book/INTRODUCTION.md", "Introduction")]
    back = [
        ("reading-guide", "book/READING-GUIDE.md", "Diagram and example conventions"),
        ("glossary", "book/GLOSSARY.md", "Glossary"),
        ("reference-architecture", "book/REFERENCE-ARCHITECTURE.md", "ServiceMind reference architecture"),
        ("eligibility-lab", "guide/01-onboarding-eligibility.md", "Run the eligibility lab"),
        ("onboarding-demo", "guide/02-servicemind-demo.md", "Run the ServiceMind onboarding demo"),
        ("edition-notes", "book/EDITION-NOTES.md", "Companion exercises and design decisions"),
        ("companion-labs", "book/COMPANION-LABS.md", "Companion labs and pilot evidence"),
    ]
    return parts, chapters, front, back


def run_chrome(chrome, args, profile):
    return subprocess.run(
        [str(chrome), "--headless", "--disable-gpu", "--disable-background-networking",
         "--no-first-run", f"--user-data-dir={profile}", *args],
        check=True, capture_output=True, encoding="utf-8", errors="replace", timeout=180,
        creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0),
    ).stdout


# Shared node styles for flowcharts and state diagrams. A diagram opts in with `Node:::store` or
# `class A,B store`. Each style also differs in border pattern, so colour is never the only cue.
FIGURE_CLASSES = """
classDef person fill:#fdf1dc,stroke:#9a6b25,stroke-width:1.4px,color:#15313d
classDef store fill:#e6f0e2,stroke:#4f7a42,stroke-width:1.4px,color:#15313d
classDef messaging fill:#eee9f6,stroke:#655387,stroke-width:1.4px,color:#15313d
classDef external fill:#f4f4f4,stroke:#5f5f5f,stroke-width:1.4px,stroke-dasharray:5 3,color:#15313d
classDef refused fill:#fbe8e5,stroke:#a3463b,stroke-width:1.6px,stroke-dasharray:2 2,color:#15313d
classDef focus fill:#ffffff,stroke:#15313d,stroke-width:2.4px,color:#15313d
"""


def with_figure_classes(diagram):
    kind = next((line.strip() for line in diagram.splitlines() if line.strip()), "")
    if kind.startswith(("flowchart", "graph", "stateDiagram")):
        return diagram.rstrip("\n") + "\n" + FIGURE_CLASSES
    return diagram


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
  tertiaryColor:'#ffffff', edgeLabelBackground:'#ffffff',
  clusterBkg:'#f6f9fa', clusterBorder:'#7e98a1', titleColor:'#15313d',
  actorBkg:'#eaf2f5', actorBorder:'#496a77', actorTextColor:'#15313d', actorLineColor:'#7e98a1',
  signalColor:'#345660', signalTextColor:'#15313d', labelBoxBkgColor:'#eaf2f5',
  labelBoxBorderColor:'#496a77', labelTextColor:'#15313d', loopTextColor:'#15313d',
  noteBkgColor:'#f4eee0', noteBorderColor:'#a08a5a', noteTextColor:'#15313d'},
  themeCSS:'.edgeLabel rect, .labelBkg { opacity: 1 !important; } ' +
    '.flowchart-link, .transition, .messageLine0, .messageLine1 { stroke-width: 1.6px; } ' +
    '.cluster rect { stroke-width: 1.2px; }',
  flowchart:{htmlLabels:false, wrappingWidth:150, nodeSpacing:34, rankSpacing:42, padding:12, diagramPadding:8},
  state:{nodeSpacing:34, rankSpacing:42},
  sequence:{mirrorActors:false, wrap:true, width:104, actorMargin:20, messageMargin:30,
    diagramMarginX:12, diagramMarginY:8}});
mermaid.run({querySelector:'.mermaid'}).then(() => {
  const proof = document.createElement('pre');
  proof.id = 'svg-results';
  proof.textContent = JSON.stringify([...document.querySelectorAll('.mermaid svg')].map(svg => {
    svg.removeAttribute('style');
    svg.removeAttribute('aria-roledescription');
    svg.setAttribute('xmlns','http://www.w3.org/2000/svg');
    // An opaque backing keeps lines and labels visible on dark e-reader pages.
    const box = svg.viewBox.baseVal;
    const backing = document.createElementNS('http://www.w3.org/2000/svg', 'rect');
    [['x', box.x], ['y', box.y], ['width', box.width], ['height', box.height], ['fill', '#ffffff']]
      .forEach(([name, value]) => backing.setAttribute(name, value));
    svg.insertBefore(backing, svg.querySelector(':scope > g'));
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
        '<pre class="mermaid">' + escape(with_figure_classes(diagram)) + '</pre>' for diagram, _ in figures.values()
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
    for label, style in CALLOUTS.items():
        html = html.replace(f"<p><strong>{label}.</strong>", f'<p class="callout {style}"><strong>{label}.</strong>')
    html = re.sub(r'(<h2>Run, expect, break</h2>.*?<p><strong>Break\.</strong>.*?</p>(?:\s*<pre>.*?</pre>)*)',
                  r'<div class="lab">\1</div>', html, count=1, flags=re.S)
    for index in range(1, count + 1):
        name = f"{key}-{index}"
        svg, caption, description = figures[name]
        if medium == "web":
            encoded = b64encode(svg.encode("utf-8")).decode("ascii")
            address = "data:image/svg+xml;base64," + encoded
        else:
            address = f"figures/{name}.svg"
        block = (f'<figure role="group"><img src="{address}" alt="{escape(description, quote=True)}" />'
                 f'<figcaption>{MD.renderInline(caption)}</figcaption></figure>')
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
