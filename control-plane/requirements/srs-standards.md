# SRS intake

The factory accepts SRS text as pdf, docx, xlsx, csv, md, or txt, up to 20 MB. It does not require a particular template.

What it can extract today:

- Numbered functional lines (`FR-1.`, `REQ-1.`).
- Numbered non-functional lines (`NFR-1.`).
- Other sentences that contain shall, must, should, or will.

What it records with the sentence: file name, and a locator (line, page, sheet, or row) when the extractor for that format provides one.

What it will not do: turn a heading, a department logo, or a blank section into a requirement. One films FRS PDF exists under Meghalaya (`MeghalayaUIP/Documents/FILMS/...(FRS).pdf`). It was not parsed during discovery and is not loaded as a factory rule.
