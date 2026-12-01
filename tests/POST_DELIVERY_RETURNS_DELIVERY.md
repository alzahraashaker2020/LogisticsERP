# Phase 16 — post-delivery returns and customer goods refunds

Source installed in the original LogisticsERP project on D:. SQL deployment is limited to `LogisticsERP_AuthIntegration` on `.\MAXSYSTEM`. `LogisticsERP_Test` is unchanged. Run the three Phase16 SQL files in order: PostDeliveryReturns_Deployment, FinanceSupport, ReportingSupport. Each file rejects any other database. Previous phases must already be installed.

## Approved rules

- Company refunds exactly the confirmed goods amount actually collected, after physical return to the merchant. It records the cash/bank refund and evidence; it does not send money through a bank integration.
- Original shipping fee and original courier/agent regional fixed entitlement stay due. No new pickup charge or pickup entitlement is created.
- Unpaid original shipping is charged to the merchant. Goods and shipping stay separate.
- An approved unpaid merchant claim is reduced first. Already confirmed payments are preserved; any remainder becomes merchant debt and is deducted from future eligible settlements. Reversing a previous payment offsets the refund against the newly unpaid claim without posting the refund twice.
- Obsolete draft settlements/payments are cancelled with history when recording the refund. Active returns freeze the related merchant payout and further goods collection. Rejecting a return releases this freeze.
- No goods collection means physical completion closes the return without a fictional monetary refund. Partial collection means refund the actual collected value, not the order total. Partial goods returns and repeated post-delivery returns of the same shipment are outside this phase.

## API flow

Base: `/api/v1/shipments/{id}/post-delivery-returns`

| Operation | Method/path | Required permission |
|---|---|---|
| List/detail | GET base or `/{returnId}` | OPS_POST_RETURNS_READ |
| Request | POST base | OPS_POST_RETURNS_REQUEST |
| Review | PATCH `/{returnId}/approve` or `/reject` | OPS_POST_RETURNS_REVIEW |
| Assign pickup | PATCH `/{returnId}/assign` | OPS_POST_RETURNS_ASSIGN |
| Confirm pickup | PATCH `/{returnId}/pickup` | OPS_POST_RETURNS_PICKUP |
| Warehouse receipt | PATCH `/{returnId}/receive` | OPS_POST_RETURNS_RECEIVE |
| Return to merchant | PATCH `/{returnId}/complete` | OPS_POST_RETURNS_COMPLETE |
| Record customer refund | PATCH `/{returnId}/refund` | FIN_CUSTOMER_REFUNDS_CREATE |

Every mutation requires the current quoted **shipment** ETag in `If-Match`. Missing returns 428, stale returns 412, invalid fields 400, business conflicts 409, foreign company records 404, insufficient permissions 403. All PATCH operations accept JSON, including `{}` for actions without extra fields.

Request: `{"reasonCode":"CUSTOMER_RETURN","notes":"Customer reason"}`.
Reject: `{"notes":"Review rejection reason"}`.
Assign: `{"holderType":"COURIER","holderId":123}` or AGENT.
Receive: `{"warehouseId":123}`. Warehouse must be active in the shipment branch.
Refund: `{"amount":200,"method":"CASH","reference":"Signed receipt","requestId":"nonzero-guid"}`. BANK_TRANSFER is also accepted. Full actual goods amount only, positive, two decimal places. A same-key/same-payload retry replays the existing refund; changed fields conflict. One monetary refund per return.

State sequence: REQUESTED → APPROVED → PICKUP_ASSIGNED → PICKED_UP → AT_WAREHOUSE → RETURNED_TO_MERCHANT → CLOSED. Rejection allows a replacement request. Shipment remains DELIVERED during review, changes to RETURN_IN_PROGRESS on pickup, then RETURNED_TO_WAREHOUSE and RETURNED_TO_MERCHANT. One open custody record is preserved; all actions have actor/time/history/audit records.

Financial account responses expose CUSTOMER_REFUND debt sources; settlement responses expose `customerRefundDeduction` separately from `shippingFeeDeduction`. Return detail exposes amount, method, reference, deducted unpaid claims, reserved future deductions, recovered future deductions and remaining recovery. Cash summaries separate cash and bank customer refunds; cash refunds reduce recorded cash movement. Reconciliation includes refund ledger and coverage/reservation/recovery balances. These reports describe recorded transactions, not a verified physical cash count.

## Verification

25 new integration tests cover courier and agent custody, no collection, partial collection, paid/unpaid shipping, unpaid/partial/fully paid merchant claims, future debt recovery, payment reversal, obsolete draft cancellation, recovery reservation cancellation, concurrent requests/refund replay, state/field/header validation, company isolation, independent refund permission, inactive holders/warehouses, cash/bank reports, Swagger headers, and transactional rollback after an injected audit failure. The complete original-source suite result is saved as `phase16-post-delivery-returns-original.trx` alongside this file.

Runtime SQL account remains limited: API stored procedure execution, no direct financial reads/writes, no sysadmin/db_owner and no access to LogisticsERP_Test. Deployment uses administrator credentials only for isolated test schema changes and test fixtures.

Original-source verification: **225 passed, 0 failed, 0 skipped**, including all **25 post-delivery return tests**, using the limited SQL account. Verified runtime API execution allowed and direct finance execution/refund table access denied. No failure-injection triggers or test API listener remain.
