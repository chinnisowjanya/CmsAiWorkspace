# BRS intake

A business rule is a trace record, not a second parser. A numbered `BR` line, or any kept sentence that says shall or must, receives `BR-{requirement key}`.

Fee slabs, SLA hours, and approval matrices are business rules only when the uploaded sentence states them. The factory does not copy `USP_GETCFEAPPROVALSWITHFEE` or any other procedure into the rule. If the sentence says "reasonable" or "etc", the rule is marked ambiguous and is not expanded.
