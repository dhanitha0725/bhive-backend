# BhiVE owner workflows

## Confirmed scope

The paying business is a tenant. Its owner manages customers, quotations, invoices, configurable discounts and receipts. Customers have no accounts. The owner downloads documents and shares them manually. Customer acceptance happens outside BhiVE. There is no internal approval step. Use LKR only, with no tax calculation in this version. Track advances, partial payments and outstanding balances. Email delivery and AI analysis are future work.

## Proposed document lifecycle

```mermaid
flowchart TD
    C[Select customer] --> Q[Prepare quotation]
    Q --> S[Save quoted terms and download PDF]
    S --> A[Owner records customer acceptance]
    A --> D[Create draft invoice automatically]
    C -->|Direct billing| D
    D --> F[Add agreed extras as separate lines]
    F --> I[Issue invoice and download PDF]
    I --> B[Track balance until paid]
    S -->|Advance received| P[Record payment once]
    D -->|Advance received| P
    I -->|Partial or full payment| P
    P --> B
```

Allow direct invoices for agreed-price work, repeat orders and small jobs. Both paths share draft editing, issuance, payments and PDF generation. For quoted work, save the quoted customer details, lines, discount calculation and total when preparing the customer-facing version. Record acceptance and create its draft invoice in one transaction. A unique key on company and source quotation makes repeat clicks return the existing invoice. Direct invoices have a null source quotation.

Preserve the accepted price. Add revision or modification charges as itemized extras with descriptions and amounts before issue. Proposed default: extras are outside the original discount. For direct billing apply current settings to eligible service lines and freeze the price at issue. Require a due date and assign the company-local invoice number on issue. Keep issued line items fixed. Later work can use a separate invoice referencing the original. PDF downloads can show receipts and remaining balance as of the download date.

## Pricing decisions

Each company can configure one optional rule with a threshold and percentage. A rule applies to the entire eligible subtotal when the subtotal strictly exceeds its threshold. For example, a company can configure 8% above LKR 25,000. At exactly that amount the example discount is zero. The first implementation rounds each line and then the discount to two decimal places using midpoint rounding away from zero. This rounding convention is a working assumption.

Later allow the owner to choose a metric (subtotal or workload units), comparison, threshold and benefit (percentage or fixed LKR amount). Validate inputs against these supported options. Define how workload units combine and how competing rules interact before enabling multiple rules. Keep the original calculation on each document when settings change.

## Proposed logical data model

```mermaid
erDiagram
    COMPANY ||--|| OWNER_MEMBERSHIP : grants
    USER ||--|| OWNER_MEMBERSHIP : holds
    COMPANY ||--o| DISCOUNT_RULE : configures
    COMPANY ||--o{ CUSTOMER : serves
    CUSTOMER ||--o{ BILLING_RECORD : has
    BILLING_RECORD ||--o| QUOTATION : includes
    BILLING_RECORD ||--o| INVOICE : includes
    BILLING_RECORD ||--o{ PAYMENT : receives
    QUOTATION ||--|{ QUOTATION_LINE : lists
    INVOICE ||--|{ INVOICE_LINE : lists
```

A billing record groups one customer's work, its optional quotation, its invoice and all payments. Create it together with the first document. Each document and payment belongs to one record. Enforce tenant-scoped foreign keys and one quotation and one invoice per record. If storing a source quotation reference, constrain it to the same tenant and billing record. Keep membership lookup separate from company data access.

Record the actual amount, receipt date, reference and unique submission key for each payment. Requested advances are terms only. Conversion keeps the same billing record, so no receipts need copying. Reject duplicate submissions and concurrent overpayments by checking the available balance under a transaction lock. Flag a declined quotation with an advance for resolution and retain the receipt history. Confirm the refund process before accepting live funds.

## Acceptance example and dashboard

The company receives an advance in January, issues the invoice in February and receives another payment in February.

| Event | LKR | Result |
| --- | ---: | --- |
| Service subtotal | 250,000 | Eligible for 8% |
| Discount | 20,000 | Quoted total 230,000 |
| January advance received | 50,000 | Cash received in January 50,000 |
| Customer accepts | 0 | One draft with 50,000 already paid |
| Revision fee | 10,000 | Issue for 240,000 with 190,000 due |
| February payment | 70,000 | Total receipts 120,000 and balance 120,000 |

- **Outstanding** sums unpaid balances on issued invoices. Exclude drafts and quotations.
- **Overdue** is the portion of outstanding past the due date. Show due today separately. A paid invoice contributes zero.
- **Received** sums actual receipts by payment date, including advances. Chart monthly cash received separately from amounts invoiced. The example contributes 50,000 in January and 70,000 in February.
- **Document counts** show saved quotations and issued invoices separately. Show the amount invoiced by issue date. Avoid combining quotations and invoices into a sales total.

## Choices to confirm

Phase 1 implements draft revision and quotation issuance, acceptance, decline and expiry in the domain. Issuing a quotation freezes its lines and prices. Invoice pricing takes either the accepted quotation snapshot or a direct bill's selected rule. Draft fees are rounded to two decimals and added outside the service discount. Invoice issuance locks fees and requires a due date on or after the issue date. Application orchestration and SQL will enforce single-invoice conversion across requests.

Review sample documents for numbering, payment terms, fields and layout. Confirm the advance request format and rounding convention. Recurring billing, refunds and historical data migration still need explicit scope decisions.
