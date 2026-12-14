# Build the reader editions

The edition builder reads the chapter order from the book's contents and produces one searchable offline HTML file, one tagged PDF and one reflowable EPUB. The build renders Mermaid diagrams in Chromium and packages the resulting SVGs with the manuscript. The examples and figures share one Markdown source.

## Build

From the repository root, use Python 3, Node.js and a current Chrome or Chromium executable. Install the pinned Markdown parser and Mermaid bundle in a local build directory. The verification step also uses pypdf.

```powershell
python -m pip install -r publishing/requirements.txt
npm install --prefix artifacts/publishing-tools --no-save --no-package-lock mermaid@11.12.0
python publishing/build.py --chrome 'C:/Program Files/Google/Chrome/Application/chrome.exe' --mermaid artifacts/publishing-tools/node_modules/mermaid/dist/mermaid.min.js --output artifacts/reader-edition --author 'Thomas Tran'
python publishing/check.py artifacts/reader-edition
```

On another host, supply its Chrome or Chromium path. Before building a release, set `--edition` to the approved edition label and `--source-ref` to the available companion tag. The latter controls links to repository material outside the reader edition. A local review can use its working branch as the source reference. The build writes its files to the output directory and uses temporary browser profiles.

## Review a build

1. **Open the HTML.** Follow the contents through the first and last chapters and check relevant figures at desktop and narrow widths.
2. **Inspect the PDF.** Check bookmarks, heading hierarchy, figure labels, continued tables, code wrapping and page numbers.
3. **Validate the EPUB.** Run EPUBCheck against the EPUB and inspect it in a reflowable reading application. [EPUBCheck](https://www.w3.org/publishing/epubcheck/)
4. **Verify the companion.** Exercise the examples at the tagged revision and compare the results with the edition's stated evidence.
5. **Confirm release details.** Record approval of the byline, manuscript rights and any issuing publisher's metadata requirements.

A review edition includes the full book for proofreading and layout review. Use the [publication plan](../book/PLAN.md) and [roadmap](../ROADMAP.md) to track the technical and release gates.
