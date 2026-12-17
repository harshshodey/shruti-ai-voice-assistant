"""Extract text only. Input path and output pages travel over private pipes."""
import json
import logging
from pathlib import Path
import sys
import re

logging.disable(logging.CRITICAL)
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "runtime" / "pdf-reader"))


def textbook(stream):
    import pypdfium2 as pdf
    pages, starts, inferred = [], [], []
    remaining = 750000
    stream.seek(0)
    with pdf.PdfDocument(stream) as doc:
        for index in range(min(400, len(doc))):
            if remaining <= 0:
                break
            page = doc[index]
            try:
                textpage = page.get_textpage()
                try:
                    raw = textpage.get_text_bounded()
                finally:
                    textpage.close()
            finally:
                page.close()
            lines = [s.strip() for s in raw[:400].splitlines() if s.strip()]
            text = re.sub(r"[\s\x00-\x1f]+", " ", raw).strip()
            if not re.search(r"\.{4}|contents\b", text[:160], re.I):
                match = re.match(r"(?:chapter|unit)\s+0*(\d{1,3})\b", text, re.I)
                if match:
                    starts.append([int(match[1]), index])
                # Some scans omit chapter numerals but retain the title and Introduction.
                for pos in range(1, min(4, len(lines))):
                    if re.fullmatch(r"(?:1[.,]?\s+)?Introduction[.:]?", lines[pos], re.I):
                        title = " ".join(lines[:pos])
                        if 5 <= len(title) <= 110 and re.search("[A-Za-z]{4}", title):
                            inferred.append(index)
                        break
            pages.append(text[:remaining])
            remaining -= len(text)
        if not starts and len(inferred) >= 2 and re.match(r"^1[. ]", pages[inferred[0]]):
            starts = [[i+1, p] for i, p in enumerate(inferred)]
            guessed = True
        else:
            guessed = False
        return dict(pages=pages, starts=starts, inferred=guessed,
                    limited=len(pages) < len(doc) or remaining < 0)


def read():
    from pypdf import PdfReader
    path = Path(sys.stdin.buffer.readline().decode("utf-8").strip())
    if path.suffix.lower() != ".pdf":
        return {"error": "invalid"}
    with path.open("rb") as stream:
        size = stream.seek(0, 2)
        if size > 96 * 1024 * 1024:
            return {"error": "large"}
        stream.seek(0)
        if stream.read(5) != b"%PDF-":
            return {"error": "invalid"}
        stream.seek(0)
        reader = PdfReader(stream)
        if reader.is_encrypted:
            return {"error": "locked"}
        if size > 32 * 1024 * 1024 or len(reader.pages) > 100:
            return textbook(stream)
        pages = []
        remaining = 120000
        limited = False
        for page in reader.pages:
            if len(pages) >= 100 or remaining <= 0:
                limited = True
                break
            text = re.sub(r"[\s\x00-\x1f]+", " ", page.extract_text()).strip()
            if len(text) > remaining:
                limited = True
            pages.append(text[:remaining])
            remaining -= len(text)
        return {"pages": pages, "limited": limited}


if __name__ == "__main__":
    try:
        result = read()
    except ImportError:
        result = {"error": "setup"}
    except Exception:
        result = {"error": "invalid"}
    print(json.dumps(result, ensure_ascii=True))
