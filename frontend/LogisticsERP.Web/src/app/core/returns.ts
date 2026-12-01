import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { VersionedShipment } from './operations';
import { version } from './cash';
import { map } from 'rxjs';
export function returnUtc(value: string | null | undefined) {
  return value && !/(?:Z|[+-]\d{2}:\d{2})$/i.test(value) ? value + 'Z' : value;
}
export type ReturnKind = 'normal' | 'post';
export type ReturnAction =
  | 'REQUEST'
  | 'APPROVE'
  | 'REJECT'
  | 'START'
  | 'ASSIGN'
  | 'PICKUP'
  | 'RECEIVE'
  | 'COMPLETE'
  | 'CANCEL'
  | 'CANCEL_PICKUP'
  | 'REFUND';
export interface ReturnRecord {
  id: number;
  shipmentId: number;
  reasonCode: string;
  notes?: string | null;
  status: string;
  requestedAt: string;
  reviewedAt?: string | null;
  closedAt?: string | null;
  pickups?: {
    id: number;
    courierId?: number;
    agentId?: number;
    status: string;
    assignedAt: string;
    receivedAt?: string;
  }[];
  history?: {
    action: string;
    status: string;
    previousStatus?: string;
    notes?: string;
    occurredAt: string;
    actorId: number;
  }[];
  refund?: {
    id: number;
    amount: number;
    method: string;
    reference: string;
    refundedAt: string;
    remainingRecovery: number;
    deductedFromUnpaidSettlements: number;
    reservedRecovery: number;
    recoveredFromFutureSettlements: number;
  } | null;
}
export interface RefundBody {
  amount: number;
  method: 'CASH' | 'BANK_TRANSFER';
  reference: string;
  requestId: string;
}
export const returnNames: Record<string, string> = {
  REQUESTED: 'مطلوب',
  APPROVED: 'معتمد',
  REJECTED: 'مرفوض',
  IN_PROGRESS: 'جارٍ الرجوع',
  COMPLETED: 'تم التسليم للتاجر',
  PICKUP_ASSIGNED: 'مسند للالتقاط',
  PICKED_UP: 'استُلم من العميل',
  AT_WAREHOUSE: 'في مخزن المرتجعات',
  RETURNED_TO_MERCHANT: 'سُلّم للتاجر؛ بانتظار رد قيمة البضاعة',
  CLOSED: 'مغلق',
  CANCELLED: 'ملغي',
  ASSIGNED: 'بانتظار الالتقاط',
  RECEIVED: 'تم الالتقاط',
};
export const actionNames: Record<ReturnAction, string> = {
  REQUEST: 'طلب مرتجع',
  APPROVE: 'اعتماد طلب المرتجع',
  REJECT: 'رفض طلب المرتجع',
  START: 'بدء الرجوع للفرع',
  ASSIGN: 'إسناد التقاط المرتجع',
  PICKUP: 'استلام المرتجع من العميل',
  RECEIVE: 'استلام المرتجع بالمخزن',
  COMPLETE: 'تسليم المرتجع للتاجر',
  CANCEL: 'إلغاء المرتجع قبل الالتقاط',
  CANCEL_PICKUP: 'إلغاء إسناد الالتقاط',
  REFUND: 'تسجيل رد قيمة البضاعة للعميل',
};
export function returnPermission(kind: ReturnKind, action: ReturnAction) {
  if (action === 'REFUND') return 'FIN_CUSTOMER_REFUNDS_CREATE';
  const suffix = action === 'APPROVE' || action === 'REJECT' ? 'REVIEW' : action;
  return `${kind === 'normal' ? 'OPS_RETURNS' : 'OPS_POST_RETURNS'}_${suffix}`;
}
export const ordinaryActions: ReturnAction[] = [
  'REQUEST',
  'APPROVE',
  'REJECT',
  'START',
  'RECEIVE',
  'COMPLETE',
];
export const postActions: ReturnAction[] = [
  'REQUEST',
  'APPROVE',
  'REJECT',
  'ASSIGN',
  'CANCEL_PICKUP',
  'CANCEL',
  'PICKUP',
  'RECEIVE',
  'COMPLETE',
  'REFUND',
];
export const returnPermissions = [
  ...new Set([
    'OPS_RETURNS_READ',
    'OPS_POST_RETURNS_READ',
    ...ordinaryActions.map((a) => returnPermission('normal', a)),
    ...postActions.map((a) => returnPermission('post', a)),
  ]),
];
export function eligibleReturn(
  kind: ReturnKind,
  action: ReturnAction,
  row: VersionedShipment,
  last: ReturnRecord | undefined,
) {
  const ship = row.shipment;
  if (action === 'REQUEST')
    return kind === 'normal'
      ? ['CUSTOMER_REFUSED', 'RECEIVED_BY_COURIER', 'RECEIVED_BY_AGENT'].includes(ship.status) &&
          ['COURIER', 'AGENT'].includes(ship.location) &&
          (!last || ['REJECTED'].includes(last.status))
      : ship.status === 'DELIVERED' &&
          ship.location === 'CUSTOMER' &&
          (!last || ['REJECTED', 'CANCELLED'].includes(last.status));
  if (!last) return false;
  if (kind === 'normal') {
    return (
      (
        {
          APPROVE: last.status === 'REQUESTED' && ship.status === 'RETURN_REQUESTED',
          REJECT: last.status === 'REQUESTED' && ship.status === 'RETURN_REQUESTED',
          START: last.status === 'APPROVED' && ship.status === 'RETURN_APPROVED',
          RECEIVE: last.status === 'IN_PROGRESS' && ship.status === 'RETURN_IN_PROGRESS',
          COMPLETE: last.status === 'IN_PROGRESS' && ship.status === 'RETURNED_TO_WAREHOUSE',
        } as Partial<Record<ReturnAction, boolean>>
      )[action] ?? false
    );
  }
  return (
    (
      {
        APPROVE: last.status === 'REQUESTED',
        REJECT: last.status === 'REQUESTED',
        ASSIGN: last.status === 'APPROVED',
        CANCEL:
          ['REQUESTED', 'APPROVED', 'PICKUP_ASSIGNED'].includes(last.status) &&
          ship.location === 'CUSTOMER',
        CANCEL_PICKUP: last.status === 'PICKUP_ASSIGNED' && ship.location === 'CUSTOMER',
        PICKUP: last.status === 'PICKUP_ASSIGNED' && ship.location === 'CUSTOMER',
        RECEIVE: last.status === 'PICKED_UP' && ship.location !== 'CUSTOMER',
        COMPLETE: last.status === 'AT_WAREHOUSE' && ship.location === 'WAREHOUSE',
        REFUND:
          last.status === 'RETURNED_TO_MERCHANT' &&
          ship.status === 'RETURNED_TO_MERCHANT' &&
          !last.refund,
      } as Partial<Record<ReturnAction, boolean>>
    )[action] ?? false
  );
}
@Injectable({ providedIn: 'root' })
export class ReturnsApi {
  private http = inject(HttpClient);
  read(kind: ReturnKind, id: number) {
    return this.http
      .get<ReturnRecord[]>(
        `/api/v1/shipments/${id}/${kind === 'normal' ? 'returns' : 'post-delivery-returns'}`,
      )
      .pipe(
        map((rows) =>
          rows.map((r) => ({
            ...r,
            requestedAt: returnUtc(r.requestedAt)!,
            reviewedAt: returnUtc(r.reviewedAt),
            closedAt: returnUtc(r.closedAt),
            pickups: r.pickups?.map((p) => ({
              ...p,
              assignedAt: returnUtc(p.assignedAt)!,
              receivedAt: returnUtc(p.receivedAt) ?? undefined,
            })),
            history: r.history?.map((h) => ({ ...h, occurredAt: returnUtc(h.occurredAt)! })),
            refund: r.refund
              ? { ...r.refund, refundedAt: returnUtc(r.refund.refundedAt)! }
              : r.refund,
          })),
        ),
      );
  }
  mutate(
    kind: ReturnKind,
    row: VersionedShipment,
    action: ReturnAction,
    id: number | undefined,
    body: unknown,
  ) {
    const root = `/api/v1/shipments/${row.shipment.id}/${kind === 'normal' ? 'returns' : 'post-delivery-returns'}`;
    return this.http.request(
      action === 'REQUEST' ? 'POST' : 'PATCH',
      action === 'REQUEST' ? root : `${root}/${id}/${action.toLowerCase()}`,
      { body, headers: { 'If-Match': version(row.etag) }, observe: 'response' },
    );
  }
}
