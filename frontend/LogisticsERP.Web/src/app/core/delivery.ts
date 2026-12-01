import { inject, Injectable } from '@angular/core';
import { HttpClient, HttpResponse } from '@angular/common/http';
import { throwError } from 'rxjs';
import { VersionedShipment } from './operations';
export interface Assignment {
  id: number;
  assigneeType: 'COURIER' | 'AGENT';
  courierId: number | null;
  agentId: number | null;
  status: string;
  assignedAt: string;
  receiptConfirmedAt: string | null;
  capturedFee: number | null;
  cancelReason: string | null;
}
export interface Attempt {
  id: number;
  attemptNo: number;
  resultCode: string;
  attemptAt: string;
  receiverName: string | null;
  notes: string | null;
  scheduledAt: string | null;
}
export const deliveryResults: Record<string, string> = {
  DELIVERED: 'تم التسليم',
  CUSTOMER_REFUSED: 'رفض العميل',
  CUSTOMER_NOT_AVAILABLE: 'العميل غير متواجد',
  PHONE_CLOSED_NO_RESPONSE: 'الهاتف مغلق أو لا يرد',
  WRONG_ADDRESS: 'عنوان غير صحيح',
  RESCHEDULE: 'إعادة جدولة التوصيل',
  OTHER: 'سبب آخر',
};
export function attemptValidation(
  result: string,
  receiver: string,
  notes: string,
  scheduled: string,
): string | null {
  if (!Object.hasOwn(deliveryResults, result)) return 'اختر نتيجة توصيل صالحة.';
  if (result === 'DELIVERED' && (!receiver.trim() || receiver.trim().length > 200))
    return 'اكتب اسم مستلم صالح، حتى ٢٠٠ حرف.';
  if (result !== 'DELIVERED' && (!notes.trim() || notes.trim().length > 1000))
    return 'اكتب تفاصيل المحاولة، حتى ١٠٠٠ حرف.';
  if (notes.length > 1000) return 'الملاحظات يجب ألا تتجاوز ١٠٠٠ حرف.';
  if (
    result === 'RESCHEDULE' &&
    (!scheduled ||
      !Number.isFinite(new Date(scheduled).getTime()) ||
      new Date(scheduled).getTime() <= Date.now())
  )
    return 'اختر موعد إعادة توصيل في المستقبل.';
  return null;
}
export function attemptBody(result: string, receiver: string, notes: string, scheduled: string) {
  return {
    resultCode: result,
    receiverName: result === 'DELIVERED' ? receiver.trim() : null,
    notes: notes.trim() || null,
    scheduledAt: result === 'RESCHEDULE' ? new Date(scheduled).toISOString() : null,
  };
}
export const deliveryPermissions = [
  'OPS_ASSIGNMENTS_READ',
  'OPS_ASSIGNMENTS_CREATE',
  'OPS_ASSIGNMENTS_CONFIRM',
  'OPS_ASSIGNMENTS_CANCEL',
  'OPS_DELIVERY_READ',
  'OPS_DELIVERY_DISPATCH',
  'OPS_DELIVERY_ATTEMPTS_CREATE',
];
@Injectable({ providedIn: 'root' })
export class DeliveryApi {
  private http = inject(HttpClient);
  assignments(id: number) {
    return this.http.get<Assignment[]>(`/api/v1/shipments/${id}/assignments`);
  }
  attempts(id: number) {
    return this.http.get<Attempt[]>(`/api/v1/shipments/${id}/delivery-attempts`);
  }
  private write(row: VersionedShipment, path: string, method: 'POST' | 'PATCH', body: unknown) {
    if (!/^"[0-9a-fA-F]{16}"$/.test(row.etag))
      return throwError(() => new Error('Read shipment before mutation'));
    return this.http.request<unknown>(method, `/api/v1/shipments/${row.shipment.id}/${path}`, {
      body,
      headers: { 'If-Match': row.etag },
      observe: 'response',
    });
  }
  assign(row: VersionedShipment, type: 'COURIER' | 'AGENT', id: number) {
    return this.write(row, 'assignment', 'POST', { assigneeType: type, assigneeId: id });
  }
  confirm(row: VersionedShipment, id: number) {
    return this.write(row, `assignment/${id}/confirm`, 'PATCH', null);
  }
  cancel(row: VersionedShipment, id: number, reason: string) {
    return this.write(row, `assignment/${id}/cancel`, 'PATCH', { reason: reason.trim() });
  }
  dispatch(row: VersionedShipment) {
    return this.write(row, 'out-for-delivery', 'PATCH', null);
  }
  attempt(
    row: VersionedShipment,
    result: string,
    receiver: string,
    notes: string,
    scheduled: string,
  ) {
    const error = attemptValidation(result, receiver, notes, scheduled);
    return error
      ? throwError(() => new Error(error))
      : this.write(
          row,
          'delivery-attempts',
          'POST',
          attemptBody(result, receiver, notes, scheduled),
        );
  }
}
