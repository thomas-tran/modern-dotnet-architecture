"""Check the generated reader formats for complete chapter and figure coverage."""
from argparse import ArgumentParser
from html.parser import HTMLParser
from pathlib import Path
import re
from urllib.parse import urlsplit
from xml.etree import ElementTree as ET
from zipfile import ZipFile, ZIP_STORED

from pypdf import PdfReader


class WebProof(HTMLParser):
    def __init__(self):
        super().__init__(convert_charrefs=True)
        self.ids = set()
        self.links = set()
        self.figures = 0
        self.part_labels = 0

    def handle_starttag(self, tag, attributes):
        attrs = dict(attributes)
        if "id" in attrs:
            assert attrs["id"] not in self.ids, attrs["id"]
            self.ids.add(attrs["id"])
        if tag == "a":
            link = urlsplit(attrs["href"])
            if not link.scheme and not link.path:
                self.links.add(link.fragment)
        if tag == "p" and attrs.get("class") == "part-label":
            self.part_labels += 1
        if tag == "img":
            assert attrs.get("alt") and attrs["src"].startswith("data:image/svg+xml;base64,")
            self.figures += 1


def main():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("edition", type=Path)
    args = parser.parse_args()
    base = args.edition / "architecting-modern-dotnet-applications"
    chapters = {f"chapter-{i:02}" for i in range(1, 41)}
    html = WebProof()
    html.feed(base.with_suffix(".html").read_text(encoding="utf-8"))
    assert chapters <= html.ids and not html.links - html.ids
    assert chapters <= html.links
    assert html.figures >= 78
    assert html.part_labels == 8
    with ZipFile(base.with_suffix(".epub")) as archive:
        mimetype = archive.infolist()[0]
        assert mimetype.filename == "mimetype" and mimetype.compress_type == ZIP_STORED
        assert archive.read(mimetype) == b"application/epub+zip"
        package = ET.fromstring(archive.read("EPUB/package.opf"))
        ns = {"opf": "http://www.idpf.org/2007/opf"}
        spine = {item.get("idref") for item in package.findall("opf:spine/opf:itemref", ns)}
        assert chapters <= spine
        xhtml = {"html": "http://www.w3.org/1999/xhtml"}
        labels = sum(len(ET.fromstring(archive.read(f"EPUB/{key}.xhtml")).findall(
            ".//html:p[@class='part-label']", xhtml)) for key in chapters)
        assert labels == 8
        assert len([p for p in archive.namelist() if p.endswith(".svg")]) == html.figures
    pdf = PdfReader(base.with_suffix(".pdf"))
    bookmarks = {int(match[1]) for node in pdf.outline if hasattr(node, "title")
                 if (match := re.match(r"Chapter\s*(\d+)\.", node.title))}
    assert bookmarks == set(range(1, 41)), bookmarks
    assert pdf.trailer["/Root"].get("/StructTreeRoot"), "PDF lacks structural tags"
    assert all(page.extract_text().strip() for page in pdf.pages), "Empty page in print proof"
    print(f"40 chapters in all formats, {html.figures} figures, {len(pdf.pages)} tagged PDF pages")


if __name__ == "__main__":
    main()
