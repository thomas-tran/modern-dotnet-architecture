"""Check reader contents, chapter headings and local links against the editorial proposal."""
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
BOOK = ROOT / "book"


def read(path):
    return path.read_text(encoding="utf-8")


def outline(text):
    result = []
    for line in text.splitlines():
        part = re.fullmatch(r"#{2,3} (Part [IVX]+ .+)", line)
        row = re.match(r"\| (\d+) \| ([^|]+?) \|", line)
        if part:
            result.append((part[1], []))
        elif row:
            title = re.sub(r"\[([^]]+)\]\([^)]+\)", r"\1", row[2])
            result[-1][1].append((int(row[1]), title))
    return result


def main():
    proposal = outline(read(BOOK / "PROPOSAL.md"))
    contents = read(BOOK / "CONTENTS.md")
    if outline(contents) != proposal:
        raise ValueError("Contents differ from the part names, chapter titles or order in the proposal")
    chapters = dict(item for _, rows in proposal for item in rows)
    if len(proposal) != 8 or list(chapters) != list(range(1, 41)):
        raise ValueError("Expected eight parts and forty consecutive chapters")
    seen = set()
    for path in (BOOK / "chapters").glob("*.md"):
        n = int(path.name.split("-", 1)[0])
        title = chapters[n]
        if n in seen or read(path).splitlines()[0] != f"# Chapter {n}. {title}":
            raise ValueError(f"Unexpected chapter heading or number in {path}")
        manuscript = read(path)
        if re.search(r"^```(?:python|py)\b|^\s*python(?:3)?\s", manuscript, re.M | re.I):
            raise ValueError(f"Reader exercise uses an unsupported application language: {path}")
        if any(marker in manuscript for marker in ["\u00e2\u20ac", "\u00c2\u00b7", "\ufffd"]):
            raise ValueError(f"Damaged text encoding in {path}")
        fences = re.findall(r"^```[^\n]*$", manuscript, re.M)
        if len(fences) % 2:
            raise ValueError(f"Unclosed code fence in {path}")
        figures = re.findall(r"^```mermaid\n(.*?)^```$", manuscript, re.M | re.S)
        captions = re.findall(r"^\*Figure (\d+)\.(\d+)\. .+\*$", manuscript, re.M)
        expected = [(str(n), str(i)) for i in range(1, len(figures) + 1)]
        if not figures or captions != expected:
            raise ValueError(f"Missing or inconsistent figure numbering in {path}")
        if not any(f.lstrip().startswith("sequenceDiagram") for f in figures):
            raise ValueError(f"Missing sequence walkthrough in {path}")
        if not re.search(r"^1\. \*\*", manuscript, re.M):
            raise ValueError(f"Missing numbered walkthrough in {path}")
        headings = re.findall(r"^## (.+)$", manuscript, re.M)
        if len(set(headings)) != len(headings):
            raise ValueError(f"Repeated section heading in {path}")
        seen.add(n)
        if f"| {n} | [{title}](chapters/{path.name}) |" not in contents:
            raise ValueError(f"Chapter missing from its contents row: {path}")
    if missing := chapters.keys() - seen:
        raise ValueError(f"Missing reader chapters: {sorted(missing)}")
    for path in [*BOOK.rglob("*.md"), ROOT/"PLAN.md", ROOT/"ROADMAP.md", ROOT/"README.md"]:
        for link in re.findall(r"\]\(([^)\s]+)\)", read(path)):
            if "://" not in link and not link.startswith("#"):
                if not (path.parent / link.split("#")[0]).is_file():
                    raise ValueError(f"{path}: missing {link}")
    print(f"Verified {len(proposal)} parts, {len(chapters)} chapter titles and {len(seen)} manuscript paths.")


if __name__ == "__main__":
    main()
