# Default ClickUp report

The default completion message lists all checked ASINs under the project name.
Every row includes the supplied SKU, Buy Box status, seller and price.

The summary counts Winning, Not Winning and Needs Check. Other observed Buy Box
states such as No Buy Box are counted separately when present.

A Changes section is included only when a previous baseline exists and a selected,
watched field has actually changed. It includes each changed field with ASIN, SKU
and old/new values. The initial observation establishes the baseline.
Date, run time, check notes, URLs and derived comparison flags do not create alerts.
Unknown, empty or CAPTCHA observations do not replace an established value.

Default tracking covers all selected report data. Alert rules can narrow it.
Projects using the original default eight-field rule set use the new broader default.
Existing custom message templates are preserved. To adopt the default, open
Messages, choose Reset default and then Save messages.

Long reports are sent in multiple parts rather than truncating later changes.

Regular Google Sheet delivery uses each project's saved Connections > Report
spreadsheet. It updates Latest and daily History after a completed run.
Enable Keep a separate Run history tab to retain every run on the same date.
Changing the report Sheet while results are pending requires review, so results
are not silently redirected to another destination. Connection errors retain
pending work locally for retry.

App and project configuration files are local. Report Sheet URLs, service-account
keys and ClickUp tokens are not supplied in public release files.
