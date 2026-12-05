# Security Policy

## Supported Versions

| Version | Supported |
| ------- | --------- |
| 1.0.x (`Mafesoft.Maui.PdfViewer`) | :white_check_mark: |

## Reporting a Vulnerability

Please **do not open a public issue** for a security problem.

Report it privately with [GitHub private vulnerability reporting](https://github.com/fmazzant/PdfViewer/security/advisories/new)
(**Security** tab → **Report a vulnerability**), describing:

- the affected package and version;
- the platform and its version (Android, iOS, macOS, Windows);
- how to reproduce the problem, with the PDF if it is needed and can be shared;
- the impact you expect.

You will receive an answer as soon as possible. When the problem is confirmed, a fixed version is released and
the advisory is published with credit to the reporter, unless you prefer to stay anonymous.

## Untrusted documents

PdfViewer does not parse PDFs itself: the engine of the operating system does (`PdfRenderer` on Android, PDFKit on
iOS and macOS, `Windows.Data.Pdf` on Windows). A malformed or malicious document is a problem of that engine and is
fixed by the updates of the system; keep the devices updated. A problem in how PdfViewer handles a document, such as
a crash of the app, a hang or memory that grows without limit, is ours: report it as above.

## Downloads and the cache

`PdfSource.FromUri`, `FromStream` and `FromBytes` copy the document to a file in the cache folder of the app, because
the system engines read only seekable files. That folder is private to the app, but it is not encrypted: for
confidential documents, prefer a file you manage and delete yourself. Prefer `https` URLs, and pass credentials
through a resolver of your own (`IPdfSourceResolver`) rather than in the URL.

## Passwords

The password of a protected document comes from the `PasswordRequested` event and is passed to the engine of the
system to open the document. Do not log it.
