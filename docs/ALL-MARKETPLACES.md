# All Amazon marketplaces and postcode defaults

Version 4.12.0 adds the 23 stores listed in Amazon's official store identifiers:
https://developer-docs.amazon/sp-api/docs/store-identifiers
Store domains were cross-checked against Amazon Global Selling:
https://sell.amazon.com/global-selling

| Region | Code | Store | Default postcode |
|---|---|---|---|
| Americas | US | amazon.com | 90210 |
| Americas | CA | amazon.ca | M5A 1A1 |
| Americas | MX | amazon.com.mx | 03100 |
| Americas | BR | amazon.com.br | 01001-000 |
| Europe | UK | amazon.co.uk | SW1A 1AA |
| Europe | DE | amazon.de | 10115 |
| Europe | FR | amazon.fr | 75001 |
| Europe | IT | amazon.it | 07100 |
| Europe | ES | amazon.es | 28001 |
| Europe | SE | amazon.se | 100 12 |
| Europe | NL | amazon.nl | 1000 AA |
| Europe | BE | amazon.com.be | 1000 |
| Europe | PL | amazon.pl | 00-001 |
| Europe | IE | amazon.ie | D02 X285 |
| Asia-Pacific | SG | amazon.sg | 018960 |
| Asia-Pacific | AU | amazon.com.au | 3000 |
| Asia-Pacific | JP | amazon.co.jp | 061-3601 |
| Asia-Pacific | IN | amazon.in | 533262 |
| Asia-Pacific | TR | amazon.com.tr | 38000 |
| Middle East & Africa | EG | amazon.eg | 11311 |
| Middle East & Africa | SA | amazon.sa | Optional, blank |
| Middle East & Africa | AE | amazon.ae | Optional, blank |
| Middle East & Africa | ZA | amazon.co.za | 2001 |

The 21 defaults in the supplied screenshot are reproduced exactly. Brazil and
South Africa are additional stores, using editable example postcodes. All codes
are strings so initial zeroes and internal spaces are retained.

Open Edit project > Marketplaces. Search by country, code, region or domain;
scroll to select the stores you need. Each selected store has its own ASIN/SKU
list in the project editor. All selected market runs still form one reporting
batch and produce a combined summary after every market is Done or Skipped.

New markets show the defaults above. Existing saved postcodes are kept. To apply
these defaults to an existing project, click Use default postcodes, then Apply
markets and Save project. The defaults button replaces the postcode fields in
that dialog; Cancel leaves the saved project unchanged.

For SA and AE, blank means use the current delivery location in that Amazon
browser profile. Check Notes records this mode. The app does not claim to have
verified a city or postcode in this mode. Use Amazon setup to choose a delivery
city if needed. Other stores retain postcode confirmation; if it cannot be
confirmed, the result is CHECK. Captchas continue to produce CHECK and scanning
continues with the next ASIN.

PDP prices handle decimal commas, thousands separators, common regional currency
symbols and Arabic digits. CSV/results display and Google Sheet number formats
use the selected marketplace currency. Japan uses whole-yen formatting.
Each store has an independent Amazon browser profile.

Validation uses local WebView2 fixtures for all 23 stores, fake cloud endpoints
and an isolated workspace. It covers domains, defaults, leading zeroes, optional
postcodes, search/reset/save, localized numbers, currency formats and one combined
23-market summary. These tests do not establish live coverage of every Amazon
layout or automate a delivery-location change on every country site. Unrecognized
layouts or unconfirmed offers retain CHECK behavior.

Update all PCs sharing the project to 4.12.0 before editing the expanded market list.
