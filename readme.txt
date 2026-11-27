================================================================================
 SUPPLIER EMAIL TRANSFORMER - README
================================================================================

 Location : E:\Work\ISG\SupplierEmail
 Project  : SupplierEmailTransformer  (.NET 8 console application, C#)


--------------------------------------------------------------------------------
 1. WHAT THIS APPLICATION DOES (IN ONE MINUTE)
--------------------------------------------------------------------------------

 Our booking system sends emails to suppliers (hotels, transfer companies,
 airlines and so on). These "legacy" emails are plain, old-style HTML.

 This application takes that legacy email HTML and converts it into the new,
 modern email design defined in "supplier-email-template.html".

     LEGACY HTML (string)  --->  [ SupplierEmailTransformer ]  --->  NEW HTML (string)

 Key facts:
   - It ONLY converts HTML. It does NOT send emails, and does NOT touch any database.
   - It is pure C# code (rule based). There is NO AI, NO API key, NO internet
     access and NO external service involved.
   - The booking data is never changed: names, dates, amounts, notes and links
     are copied exactly as they appear in the legacy email.
   - It handles any number of services and passengers (no limit, no truncation).
   - SAFETY RULE: if anything goes wrong, the ORIGINAL legacy HTML is returned
     unchanged, so an email can always still be sent.

 Every run gives you TWO outputs of the same result:
   1) a file called output.html (open it in a browser to see the email), and
   2) the same HTML string printed in the terminal.


--------------------------------------------------------------------------------
 2. FOLDER STRUCTURE
--------------------------------------------------------------------------------

 E:\Work\ISG\SupplierEmail\
 |
 |-- readme.txt                              <- this file
 |-- supplier-email-template.html            <- the TARGET design (reference only, never modified)
 |-- supplier-email-transformation-prompt.md <- the original conversion rules/spec (reference only)
 |-- TestingTemplates\                       <- example inputs used for manual testing
 |-- TestingTemplatesOutputs\                <- example converted outputs
 |
 |-- SupplierEmailTransformer\               <- THE APPLICATION
     |-- SupplierEmailTransformer.csproj     project file (.NET 8, package: HtmlAgilityPack)
     |-- Program.cs                          console entry point: reads input, writes the 2 outputs
     |-- HtmlEmailTransformer.cs             main class: runs the 4 steps + fallback
     |
     |-- Parsing\LegacyHtmlReader.cs         STEP 1 - reads the legacy HTML
     |-- Extraction\BookingExtractor.cs      STEP 2 - finds the booking data
     |-- Extraction\TextRules.cs                      (keywords/patterns used to recognise data)
     |-- Models\BookingData.cs                        (the data model: services, passengers ...)
     |-- Rendering\EmailTemplateRenderer.cs  STEP 3 - builds the new HTML email
     |-- Rendering\TemplateStyles.cs                  (colours/fonts/styles copied from the template)
     |-- Validation\OutputValidator.cs       STEP 4 - checks that no data was lost
     |
     |-- Testing\SampleTestRunner.cs         automatic tests (run with --test)
     |-- Samples\                            5 sample legacy emails used by the tests
     |-- TestOutput\                         results written by the tests
     |-- output.html                         result of the latest normal run


--------------------------------------------------------------------------------
 3. REQUIREMENTS
--------------------------------------------------------------------------------

 - Windows with the .NET 8 SDK (or newer SDK) installed.
   Check with:   dotnet --version
 - Internet is only needed the FIRST time, so "dotnet" can download the
   HtmlAgilityPack package. After that it works fully offline.
 - No configuration file, no API key, no database, no SMTP settings.


--------------------------------------------------------------------------------
 4. HOW TO RUN
--------------------------------------------------------------------------------

 Open a terminal (for example the VS Code terminal) and go to the project folder:

     cd E:\Work\ISG\SupplierEmail\SupplierEmailTransformer

 "dotnet run" builds the project automatically, so there is no separate build step.
 (Optional: "dotnet build" only builds and shows any compile errors.)

 Choose ONE of the ways below to give the legacy HTML to the application.

 A) From a file  (RECOMMENDED - simplest and safest for special characters)

     dotnet run -- --file "..\TestingTemplates\supplier-email-booking-500301.html"

 B) Paste the HTML directly into the terminal

     dotnet run

    Then paste the complete legacy HTML. Input finishes automatically when the
    line containing </html> is pasted. If your HTML has no </html>, type END on
    its own line and press Enter (or press Ctrl+Z then Enter).

 C) Pass the HTML as a string argument  (only for short HTML)

     dotnet run -- --html "<html><body>...</body></html>"

    Note: Windows PowerShell may remove double quotes (") inside the argument,
    so for real emails use option A or B.

 D) Pipe the HTML in

     type legacy.html | dotnet run                  (Command Prompt)
     Get-Content legacy.html -Raw | dotnet run      (PowerShell)

    Note: in Windows PowerShell 5.1 non-English characters (ø, é, ...) can be
    damaged by the pipe. Use option A if the email contains such characters.

 Extra options:

     dotnet run -- --file in.html --out C:\temp\result.html   save the result somewhere else
                                                              (default: output.html in the current folder)
     dotnet run -- --test                                     run all automatic tests
     dotnet run -- --help                                     show the usage text

 Note: the "--" after "dotnet run" is required; it passes the options to the app.


--------------------------------------------------------------------------------
 5. WHAT YOU SEE AFTER A RUN
--------------------------------------------------------------------------------

 OUTPUT 1 - the file
     output.html is created (or overwritten) in the folder you ran from.
     Double-click it to open it in a browser and see the new email.

 OUTPUT 2 - the HTML string in the terminal, between these markers:

     ==================== GENERATED HTML (returned string) ====================
     <!DOCTYPE html> ... the complete new email HTML ...
     ==================== END OF GENERATED HTML ====================

 Followed by a short summary, for example:

     HTML file saved : E:\...\output.html (27,492 bytes)
     File identical to returned string: True
     Request: Booking | Ref: 506728 | Services: 18 | Passengers: 2 | Notes: 0 | Total: yes
     Validation: OK — all 1234 legacy words, fragments and links are present in the output.

 The file and the printed string are always exactly the same HTML.

 Technical detail: only the HTML is written to "standard output"; markers and
 summary go to "standard error". So this captures ONLY the clean HTML:

     dotnet run -- --file in.html > result.html

 Exit codes (useful when called from a script):
     0 = converted successfully and validation passed
     1 = conversion failed (original HTML was returned), validation found
         missing data, or an unexpected error occurred
     2 = no input HTML was received


--------------------------------------------------------------------------------
 6. FULL PROCESSING FLOW (STEP BY STEP)
--------------------------------------------------------------------------------

   Legacy HTML string
        |
        v
   [Program.cs]  read input (file / paste / --html / pipe)
        |
        v
   [HtmlEmailTransformer.Transform]
        |
        |-- STEP 1  LegacyHtmlReader   : read the HTML into an ordered list of
        |                                text lines and data tables
        |-- STEP 2  BookingExtractor   : recognise what each part is
        |                                (services, passengers, notes, total ...)
        |                                and fill the BookingData model
        |-- STEP 3  EmailTemplateRenderer : write the new HTML email in the
        |                                template design
        |-- STEP 4  OutputValidator    : compare new HTML with the legacy HTML
        |                                to prove no data was lost
        |
        |-- on ANY error --> return the ORIGINAL legacy HTML (fallback)
        v
   [Program.cs]  save output.html  +  print HTML string  +  print summary


 STEP 1 - Read the legacy HTML  (Parsing\LegacyHtmlReader.cs)
   - Uses the HtmlAgilityPack library, which also copes with broken/old HTML.
   - Walks through the whole email from top to bottom, keeping the order.
   - Produces a simple list of:
       * text lines (paragraphs, headings, bold lines), with their links
       * data tables (tables that contain real rows and columns of data)
   - Layout-only tables, divs and font tags are flattened away.
   - Ignores things that are not visible content: scripts, styles, comments
     and hidden elements (display:none).
   - Images are not copied; useful image alt text and link targets are kept.
   - HTML entities (&amp; &nbsp; ...) are decoded and extra spaces removed.

 STEP 2 - Find the booking data  (Extraction\BookingExtractor.cs + TextRules.cs)
   Each table is classified by its column headers:
     - SERVICES table   : has a date column + a service or status column
                          (or rows that start with a date).
     - PASSENGERS table : has name columns (Name, First name, Last name,
                          Known as, Title ...).
     - CLIENT NOTES     : a small table with notes/remarks/comments columns.
     - KEY / VALUE      : two-column "Label | Value" tables.
     - ANYTHING ELSE    : kept as an extra table in "Additional information".
   Each text line is recognised by keywords, for example:
     - greeting ("Dear ..."), intro ("Please book ..."), section headings
       ("Passengers", "Itinerary", "Client notes" ...)
     - booking reference ("Booking ref: 506728")
     - total cost ("Total: EUR 245.00")
     - errata / safety notices attached to a service
     - sign-off and signature ("Kind regards", "Med vennlig hilsen" ...)
   Request type (decides header text, status pill and button text):
     - text says "please quote / quotation request" -> QUOTE
     - text says "please book / booking request"    -> BOOKING
     - otherwise it looks at service statuses (all "Quote" -> QUOTE,
       any "Book" -> BOOKING), else a neutral "Supplier Request".
   Golden rule: anything not recognised is NOT thrown away; it goes into the
   "Additional information" section in its original order.
   Services written as blocks of lines (instead of table rows) are also
   understood, so emails that are already in the new design can be read again.

 STEP 3 - Build the new email  (Rendering\EmailTemplateRenderer.cs + TemplateStyles.cs)
   The email is built in this fixed order, using the exact colours, fonts and
   inline styles of supplier-email-template.html:
     1. Header         : "Booking Request · 506728" / "Quote Request", status
                         pill ("Please book" / "Awaiting quote"), title, and a
                         summary line (dates, party size, number of services)
     2. Intro          : greeting and intro lines
     3. Itinerary      : one block per service - date (weekday / day month /
                         year), service name, status pill, details line,
                         full descriptions and errata notices
     4. Passengers     : one row per passenger - title, name, known as, then a
                         details line (DOB, nationality, passport, issued, expires),
                         health/dietary lines, and "Not provided: ..." listing
                         the columns that were empty for that passenger
     5. Client notes   : who + note
     6. Total cost     : amount and currency exactly as written
     7. Additional information : everything else, in original order
     8. Call-to-action : "Confirm the booking" / "Send your quote" / "Reply"
     9. Signature      : sign-off, sender details and links
    10. Footer         : booking reference
   Sections with no data are simply left out.
   Other rules:
     - Every service and passenger is rendered; there is no maximum.
     - Each service is wrapped in "SERVICE ROW n : START / END" comments.
     - Text is HTML-encoded safely; special characters (ø, é, ®) stay readable.
     - Email-friendly HTML: tables + inline styles, 600px wide on desktop,
       stacks to full width on mobile (below 560px). No JavaScript, no
       external images or stylesheets.

 STEP 4 - Validate  (Validation\OutputValidator.cs)
   The new HTML is compared with the legacy HTML:
     - every word of the legacy email must appear in the new email (at least
       as many times)
     - every longer text fragment (25+ characters) must appear in sequence
     - every link (href) must still be present
     - the output must be a complete, well-formed HTML document with no
       scripts, no external resources and no leftover template placeholders
   The result is printed as "Validation: OK ..." or as a list of what is missing.
   Validation only REPORTS problems; the converted HTML is still returned.

 FALLBACK (HtmlEmailTransformer.cs)
   If any of steps 1-4 throws an error, the original legacy HTML is returned
   unchanged, the terminal shows "Transformation failed, original HTML returned",
   and the exit code is 1. Empty or null input is rejected with an error message.


--------------------------------------------------------------------------------
 7. USING IT FROM OTHER C# CODE
--------------------------------------------------------------------------------

 The conversion is one class with one method, so it can be reused anywhere
 (for example in the real booking system before sending the email):

     using SupplierEmail;

     var transformer = new HtmlEmailTransformer();

     // Simple: string in, string out (falls back to the original HTML on error)
     string outputHtmlContent = transformer.TransformHtml(legacyHtml);

     // Detailed: also gives the extracted data and the validation report
     TransformResult result = transformer.Transform(legacyHtml);
     // result.Html          -> the new HTML (or the original on failure)
     // result.UsedFallback  -> true if the original HTML was returned
     // result.Error         -> the exception, when the fallback was used
     // result.Data          -> BookingData (services, passengers, total ...)
     // result.Validation    -> ValidationResult (IsValid, Summary(), missing items)

 The class is deterministic: the same input always gives the same output.


--------------------------------------------------------------------------------
 8. TESTING
--------------------------------------------------------------------------------

     cd E:\Work\ISG\SupplierEmail\SupplierEmailTransformer
     dotnet run -- --test

 What it tests:
   - The 5 sample emails in Samples\ :
       01-booking-mauritius-quote.html         quote request, Norwegian text, links
       02-quote-flight-empty-fields.html       flight service, empty passenger fields
       03-group-booking-12pax-11services.html  large group, errata notices, notes
       04-mixed-status-vertical-cards.html     mixed Info/Quote/Book statuses, extra table
       05-edge-cases-entities-empty.html       special characters, entities, empty cells
     For each: expected number of services/passengers/notes, request type,
     booking reference, total amount, required text, and full validation.
   - A generated stress test with 100 services and 60 passengers.
   - Any supplier-email-booking-*.html file placed directly in
     E:\Work\ISG\SupplierEmail (read only, never modified).
   - Error handling: null input, empty input, plain text input.

 Results are printed as PASS / FAIL lines, ending with:
     RESULT: X passed, Y failed
 The converted test emails are saved in the TestOutput folder so you can open
 them in a browser.

 To test a new legacy email manually: save it as a .html file and run
     dotnet run -- --file "path\to\your-email.html"
 then open output.html and check the "Validation:" line in the terminal.


--------------------------------------------------------------------------------
 9. HOW TO CHANGE THINGS (FOR DEVELOPERS)
--------------------------------------------------------------------------------

 Want to change...                           Edit this file
 ------------------------------------------  ------------------------------------
 colours, fonts, spacing of the email        Rendering\TemplateStyles.cs
 layout / order of sections / wording        Rendering\EmailTemplateRenderer.cs
 header, pill and button text per type       RequestLabels at the end of
                                             Rendering\EmailTemplateRenderer.cs
 keywords used to recognise headings,        Extraction\TextRules.cs
   columns, greetings, sign-offs, dates
 how tables/lines are classified             Extraction\BookingExtractor.cs
 data fields kept per service/passenger      Models\BookingData.cs
 what counts as "data lost"                  Validation\OutputValidator.cs
 sample tests and expected results           Testing\SampleTestRunner.cs + Samples\

 After any change, run "dotnet run -- --test" and make sure all tests pass.


--------------------------------------------------------------------------------
 10. TROUBLESHOOTING
--------------------------------------------------------------------------------

 "No legacy HTML received."
     Nothing was given as input. Use --file, or paste the HTML after "dotnet run".

 Terminal waits after pasting
     The app waits for a line containing </html>. Type END on its own line and
     press Enter (or Ctrl+Z then Enter).

 Strange characters (Ã¸, ï»¿ ...) in the output
     The input went through a PowerShell pipe with the wrong encoding.
     Use: dotnet run -- --file "your-file.html"

 "Transformation failed, original HTML returned: ..."
     The input could not be converted (for example it is not real HTML). The
     original HTML was returned on purpose. The message shows the reason.

 "Validation: ... missing word(s) ..."
     Some legacy text was not found in the new email. The listed words show
     what is missing; check the legacy layout and, if needed, the rules in
     Extraction\TextRules.cs / BookingExtractor.cs.

 "dotnet is not recognized"
     Install the .NET 8 SDK from https://dotnet.microsoft.com and reopen the terminal.

 Build error saying the file is locked / in use
     A previous run is still open. Close it (Ctrl+C) and run again.


--------------------------------------------------------------------------------
 11. SUMMARY
--------------------------------------------------------------------------------

 Input   : legacy supplier email HTML (file, paste, argument or pipe)
 Process : read -> extract booking data -> render new design -> validate
 Output  : new HTML email as output.html AND as a string in the terminal
 Safety  : no data is changed or dropped; on any error the original HTML is returned
 Needs   : .NET 8 only - no API key, no internet, no database, no email server

================================================================================
