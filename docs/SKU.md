# ASIN and SKU input

Version 4.6 supports an optional seller SKU for each ASIN.

In Project settings, paste two Excel columns with ASIN first and SKU second.
You can also type a comma-separated pair on each line.

    B000000001,WAVES-001
    B000000002,00042

CSV and TSV imports accept ASIN or Child ASIN headers and SKU, Seller SKU or
Merchant SKU headers. Header order can be reversed. Quoted CSV values are supported.
ASIN-only lists still work. An omitted SKU is saved as blank.

SKU is supplied by you. The app does not retrieve your seller SKU from Amazon.
The project supports one SKU per ASIN. Conflicting nonempty SKUs for the same ASIN
are flagged so that a report does not silently use the wrong mapping.

Mappings are saved locally, synced with the project, and captured when a run starts.
Changing a project SKU does not change the SKU recorded for an earlier run.

SKU is an optional report column under Columns > Listing.
For an existing saved column selection, enable SKU if you want it in the output.
CSV, report views, Latest, History and Run history use the selected SKU field.
SKU is appended at the end of managed Sheets to keep existing column positions.
All synced PCs should use 4.6 or later so that older clients do not drop SKU mappings.
