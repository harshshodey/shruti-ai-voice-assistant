"""Render one local draft. Input and output use pipes, never shell commands."""
import io
import json
import re
import sys

INK = "191A1E"


def article(topic, sections, notes):
    from docx import Document
    from docx.shared import Pt, Inches, RGBColor
    doc = Document()
    page = doc.sections[0]
    page.left_margin = page.right_margin = Inches(.92)
    page.top_margin = page.bottom_margin = Inches(.85)
    for style, face, size in [("Normal", "Segoe UI", 11), ("Title", "Georgia", 28),
                              ("Heading 1", "Georgia", 16)]:
        font = doc.styles[style].font
        font.name, font.size, font.color.rgb = face, Pt(size), RGBColor.from_string(INK)
    page.header.paragraphs[0].text = "SHRUTI     /     " + ("STUDY NOTES" if notes else "BRIEF")
    doc.add_heading(topic, 0)
    for heading, body in sections:
        doc.add_heading(heading, 1)
        doc.add_paragraph(body)
    page.footer.paragraphs[0].text = "Local AI draft   /   Review before sharing"
    data = io.BytesIO()
    doc.save(data)
    assert len(Document(io.BytesIO(data.getvalue())).paragraphs) == 1 + 2 * len(sections)
    return data.getvalue()


def slides(topic, sections):
    from pptx import Presentation
    from pptx.util import Inches, Pt
    from pptx.dml.color import RGBColor
    from pptx.enum.text import MSO_AUTO_SIZE
    deck = Presentation()
    deck.slide_width, deck.slide_height = Inches(13.333), Inches(7.5)
    for index, (heading, body) in enumerate(sections, 1):
        slide = deck.slides.add_slide(deck.slide_layouts[6])
        fill = slide.background.fill
        fill.solid()
        fill.fore_color.rgb = RGBColor.from_string(INK)
        def line(text, top, height, size, face="Segoe UI", color="F8F8F6"):
            frame = slide.shapes.add_textbox(Inches(.87), Inches(top), Inches(11.6), Inches(height)).text_frame
            frame.word_wrap = True
            frame.auto_size = MSO_AUTO_SIZE.TEXT_TO_FIT_SHAPE
            run = frame.paragraphs[0].add_run()
            run.text = text
            run.font.name, run.font.size = face, Pt(size)
            run.font.color.rgb = RGBColor.from_string(color)
        line("SHRUTI    /    " + topic.upper(), .5, .85, 15, color="CCCCD1")
        line(heading, 1.6, 1.65, 38, "Georgia")
        line(body, 3.45, 2.85, 23, color="DEDEE3")
        line("LOCAL DRAFT                                     %02d   /   %02d" % (index, len(sections)), 6.65, .45, 13)
    data = io.BytesIO()
    deck.save(data)
    assert len(Presentation(io.BytesIO(data.getvalue())).slides) == len(sections)
    return data.getvalue()


def sheet(topic):
    from openpyxl import Workbook, load_workbook
    from openpyxl.styles import Font, PatternFill
    from openpyxl.utils import get_column_letter
    book = Workbook()
    ws = book.active
    ws.title = "Tracker"
    ws.sheet_view.showGridLines = False
    ws.merge_cells("A1:E1")
    ws["A1"] = topic
    ws["A1"].data_type = "s"
    ws.row_dimensions[1].height = 36
    money = re.search(r"expense|budget|spending", topic, re.I)
    study = re.search(r"study|revision|exam|nimcet", topic, re.I)
    headers = (["Date", "Category", "Description", "Amount (INR)", "Notes"] if money else
               ["Date", "Subject", "Topic", "Hours", "Progress"] if study else
               ["Date", "Item", "Category", "Value", "Notes"])
    ws.append(headers)
    for i, width in enumerate([17, 24, 36, 20, 36], 1):
        ws.column_dimensions[get_column_letter(i)].width = width
    for row in range(1, 34):
        for col in range(1, 6):
            cell = ws.cell(row, col)
            cell.fill = PatternFill("solid", fgColor=INK if row < 3 else "F0F1F3" if row % 2 else "FAFAFA")
            cell.font = Font(name="Segoe UI", size=16 if row == 1 else 11, bold=row <= 2 or row == 33,
                             color="FFFFFF" if row < 3 else INK)
        if row > 2:
            ws.cell(row, 1).number_format = "dd mmm yyyy"
            ws.cell(row, 4).number_format = "#,##0.00"
    ws["C33"], ws["D33"] = "Total", "=SUM(D3:D32)"
    ws.freeze_panes, ws.auto_filter.ref = "A3", "A2:E32"
    data = io.BytesIO()
    book.save(data)
    check = load_workbook(io.BytesIO(data.getvalue())).active
    assert check["A1"].data_type == "s" and check["D33"].value == "=SUM(D3:D32)"
    return data.getvalue()


def review(topic, sections):
    from openpyxl import Workbook, load_workbook
    from openpyxl.styles import Alignment, Font, PatternFill
    from openpyxl.worksheet.datavalidation import DataValidation
    book = Workbook()
    ws = book.active
    ws.title = "Revision"
    ws.sheet_view.showGridLines = False
    ws.merge_cells("A1:D1")
    ws.append(["Section", "Key idea", "Progress", "My notes"])
    for heading, body in sections:
        ws.append([heading, body, "To review", ""])
    ws["A1"] = topic
    for letter, width in zip("ABCD", (22, 58, 18, 36)):
        ws.column_dimensions[letter].width = width
    last = len(sections) + 2
    for row in ws.iter_rows(min_row=1, max_row=last, max_col=4):
        number = row[0].row
        ws.row_dimensions[number].height = 42 if number <= 2 else 96
        for cell in row:
            if cell.value is not None:
                cell.data_type = "s"
            cell.font = Font(name="Segoe UI", size=14 if number == 1 else 11,
                             bold=number <= 2, color="FFFFFF" if number <= 2 else INK)
            cell.fill = PatternFill("solid", fgColor=INK if number <= 2 else "F1F2F4" if number % 2 else "FAFAFA")
            cell.alignment = Alignment(vertical="center", wrap_text=True)
    options = DataValidation(type="list", formula1='"To review,Practising,Mastered"', showErrorMessage=True)
    ws.add_data_validation(options)
    options.add(f"C3:C{last}")
    ws.freeze_panes = "B3"
    ws[f"B{last+2}"] = "Sections mastered"
    ws[f"C{last+2}"] = f'=COUNTIF(C3:C{last},"Mastered")'
    data = io.BytesIO()
    book.save(data)
    check = load_workbook(io.BytesIO(data.getvalue())).active
    assert [(a.value, b.value) for a, b in check[f"A3:B{last}"]] == sections
    return data.getvalue()


def assignment(topic, report):
    from docx import Document
    from docx.shared import Inches, Pt, RGBColor
    from docx.oxml import OxmlElement
    from docx.oxml.ns import qn
    from docx.opc.constants import RELATIONSHIP_TYPE as RT
    from urllib.parse import urlsplit
    refs, paragraphs = report["references"], report["paragraphs"]
    if len(refs) != len(paragraphs) or len({r["host"] for r in refs}) < 2:
        raise ValueError("Missing references")
    doc = Document()
    page = doc.sections[0]
    page.left_margin = page.right_margin = Inches(.88)
    page.top_margin = page.bottom_margin = Inches(.85)
    for name, size in [("Normal", 11), ("Title", 28), ("Heading 1", 16)]:
        font = doc.styles[name].font
        font.name = "Georgia" if name != "Normal" else "Segoe UI"
        font.size = Pt(size)
        font.color.rgb = RGBColor.from_string(INK)
    page.header.paragraphs[0].text = "SHRUTI      /      BCA     •     RESEARCH DRAFT"
    page.footer.paragraphs[0].text = "Review the references and revise in your own words before submission."
    doc.add_heading(topic[0].upper() + topic[1:], 0)
    for i, (title, body) in enumerate(zip(["Introduction", "Key concepts", "Further analysis"], paragraphs), 1):
        doc.add_heading(title, 1)
        doc.add_paragraph(body + f" [{i}]")
    doc.add_heading("Conclusion", 1)
    doc.add_paragraph(report["conclusion"] + " " + " ".join(f"[{i+1}]" for i in range(len(refs))))
    doc.add_heading("Study exercise", 1)
    doc.add_paragraph("Choose a computing problem where this topic matters. Describe the problem, apply one idea from each source and explain how you would check the result.")
    doc.add_heading("References", 1)
    doc.add_paragraph("Web pages accessed " + report["accessed"])
    for i, ref in enumerate(refs, 1):
        url = ref["url"]
        parsed = urlsplit(url)
        if parsed.scheme != "https" or (parsed.hostname or "").removeprefix("www.") != ref["host"]:
            raise ValueError("Invalid reference")
        p = doc.add_paragraph()
        p.paragraph_format.keep_together = True
        p.add_run(f'[{i}] {ref["title"]}').bold = True
        p.add_run().add_break()
        link = OxmlElement("w:hyperlink")
        link.set(qn("r:id"), p.part.relate_to(url, RT.HYPERLINK, is_external=True))
        run = p.add_run(url)
        run.underline = True
        run.font.size = Pt(10)
        link.append(run._r)
        p._p.append(link)
    data = io.BytesIO()
    doc.save(data)
    check = Document(io.BytesIO(data.getvalue()))
    if [p.hyperlinks[0].url for p in check.paragraphs if p.hyperlinks] != [r["url"] for r in refs]:
        raise ValueError("Reference readback failed")
    return data.getvalue()


def practice_paper(course, report):
    from docx import Document
    from docx.shared import Inches, Pt, RGBColor
    from docx.oxml import OxmlElement
    doc = Document()
    section = doc.sections[0]
    section.left_margin = section.right_margin = Inches(.85)
    section.top_margin = section.bottom_margin = Inches(.8)
    section.header.paragraphs[0].text = "SHRUTI      /      " + course + "     •     EXAM PREPARATION"
    section.footer.paragraphs[0].text = "Independent practice material     /     Matches do not predict exam questions."
    for name, size in [("Normal", 11), ("Title", 26)]:
        font = doc.styles[name].font
        font.name = "Georgia" if name != "Normal" else "Segoe UI"
        font.size = Pt(size)
        font.color.rgb = RGBColor.from_string(INK)
    topics, sources = report["topics"], report["papers"]
    chosen = topics[:8]
    doc.add_heading(course + " practice paper", 0)
    doc.add_paragraph(f"{len(chosen)} questions    /    {len(chosen)*4} minutes suggested    /    2 marks each")
    doc.add_paragraph("Answer without notes. Show your reasoning, then compare your work with the key.")
    for i, item in enumerate(chosen, 1):
        p = doc.add_paragraph()
        p.paragraph_format.keep_together = True
        p.paragraph_format.space_after = Pt(17)
        p.add_run(f"{i:02}    ").bold = True
        p.add_run(item["question"])
    doc.add_page_break()
    doc.add_heading("Answer key", 0)
    doc.add_paragraph("Award one mark for the main idea and one for a correct explanation or calculation.")
    for i, item in enumerate(chosen, 1):
        p = doc.add_paragraph()
        p.paragraph_format.keep_together = True
        p.add_run(f'{i:02}    {item["name"]}\n').bold = True
        p.add_run(item["answer"])
    doc.add_page_break()
    doc.add_heading("Revision priorities", 0)
    doc.add_paragraph("Start with the first three topics. Each paper counts once per topic. Weak topics gain one priority point and completed topics lose one. The table shows the original counts and first matching PDF pages.")
    for i, source in enumerate(sources, 1):
        doc.add_paragraph(f"Paper {i}   /   {source}")
    table = doc.add_table(rows=1, cols=3)
    table.style = "Light Shading"
    table.autofit = False
    table.rows[0]._tr.get_or_add_trPr().append(OxmlElement("w:tblHeader"))
    for col, width in zip(table.columns, [2.4, 1.0, 3.2]):
        col.width = Inches(width)
    for cell, label in zip(table.rows[0].cells, ["Topic", "Papers", "First matches"]):
        cell.text = label
    for t in topics:
        a, b, c = table.add_row().cells
        a.text = t["name"] + (" (" + t["status"] + ")" if t["status"] else "")
        b.text = f'{len(t["hits"])} / {len(sources)}'
        c.text = "\n".join(t["hits"])
    doc.add_paragraph("Matches use a limited set of English keywords. Check the cited pages for context and include topics the scan missed.")
    data = io.BytesIO()
    doc.save(data)
    check = Document(io.BytesIO(data.getvalue()))
    text = "\n".join(p.text for p in check.paragraphs)
    if len(check.tables[0].rows) != len(topics)+1 or not all(t["question"] in text and t["answer"] in text for t in chosen):
        raise ValueError("Incomplete practice paper")
    return data.getvalue()


def render(kind, topic, draft="", report=None):
    if kind == "paper":
        return practice_paper(topic, report)
    if kind == "assignment":
        return assignment(topic, report)
    if kind == "sheet":
        return sheet(topic)
    topic = topic[0].upper() + topic[1:]
    sections = []
    for line in draft.strip().splitlines():
        title, body = (part.strip(" #*") for part in line.split("|"))
        if not title or len(body) < 15 or body[-1] not in ".!?":
            raise ValueError("Incomplete section")
        sections.append((title, body))
    if not 4 <= len(sections) <= 12:
        raise ValueError("Incomplete draft")
    if kind == "review":
        return review(topic, sections)
    if kind == "slides":
        return slides(topic, sections)
    return article(topic, sections, kind == "notes")


if __name__ == "__main__":
    try:
        sys.stdout.buffer.write(render(**json.load(sys.stdin.buffer)))
    except Exception:
        sys.exit(1)
