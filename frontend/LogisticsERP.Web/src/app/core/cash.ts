import { inject, Injectable } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { map } from 'rxjs';
import { VersionedShipment } from './operations';
import { Page } from './models';
export interface Collection {
  id: number;
  shipmentId: number;
  deliveryAttemptId: number | null;
  amount: number;
  holderType: string;
  courierId: number | null;
  agentId: number | null;
  referenceNo: string | null;
  collectionAt: string;
  status: string;
  allocatedAmount: number;
  availableAmount: number;
}
export interface Balance {
  orderAmount: number;
  collectedAmount: number;
  remainingAmount: number;
  collections: Collection[];
}
export interface FeeCollection {
  id: number;
  amount: number;
  collectionAt: string;
  allocatedAmount: number;
  availableAmount: number;
}
export interface Charge {
  feeDue: number;
  holderShare: number | null;
  companyShare: number;
  customerCollected: number;
  merchantCharged: number;
  outstandingAmount: number;
  holderType: string | null;
  finalizedAt: string | null;
  collections: FeeCollection[];
}
export interface Handover {
  id: number;
  branchId: number;
  handoverNo: string;
  holderType: string;
  courierId: number | null;
  agentId: number | null;
  expectedAmount: number;
  handedOverAmount: number;
  status: string;
  submittedAmount: number | null;
  confirmedAmount: number | null;
  confirmedAt: string | null;
  receivedByUserId: number | null;
  createdAt: string;
  rowVersion: string;
}
export interface HandoverDetails {
  handover: Handover;
  lines: { id: number; collectionId: number; amount: number }[];
  shippingFeeLines: { id: number; shippingFeeCollectionId: number; amount: number }[];
}
export interface HandoverRequest {
  requestId: string;
  branchId: number;
  holderType: 'COURIER' | 'AGENT';
  holderId: number;
  lines: { collectionId: number; amount: number }[];
  shippingFeeLines: { shippingFeeCollectionId: number; amount: number }[];
}
export interface CashLine {
  key: string;
  kind: 'GOODS' | 'FEE';
  id: number;
  tracking: string;
  branchId: number;
  holderType: 'COURIER' | 'AGENT';
  holderId: number;
  available: number;
  amount: string;
  selected: boolean;
}
export const cashPermissions = [
  'OPS_COLLECTIONS_READ',
  'OPS_COLLECTIONS_CREATE',
  'OPS_SHIPPING_FEES_READ',
  'OPS_SHIPPING_FEES_COLLECT',
];
export const handoverPermissions = [
  'OPS_CASH_HANDOVERS_READ',
  'OPS_CASH_HANDOVERS_CREATE',
  'OPS_CASH_HANDOVERS_SUBMIT',
  'OPS_CASH_HANDOVERS_CONFIRM',
];
export function moneyCents(value: string): number | null {
  if (!/^\d{1,12}(\.\d{1,2})?$/.test(value.trim())) return null;
  const [whole, fraction = ''] = value.trim().split('.');
  const cents = Number(whole) * 100 + Number(fraction.padEnd(2, '0'));
  return cents > 0 && Number.isSafeInteger(cents) ? cents : null;
}
export function lineValidation(lines: CashLine[]): string | null {
  const selected = lines.filter((l) => l.selected);
  if (!selected.length || selected.length > 100) return 'اختر من بند واحد إلى ١٠٠ بند.';
  if (new Set(selected.map((l) => l.key)).size !== selected.length) return 'توجد بنود مكررة.';
  const first = selected[0];
  if (
    selected.some(
      (l) =>
        l.branchId !== first.branchId ||
        l.holderType !== first.holderType ||
        l.holderId !== first.holderId,
    )
  )
    return 'العهدة الواحدة يجب أن تخص نفس الفرع ونفس المندوب أو الوكيل.';
  if (
    selected.some(
      (l) => moneyCents(l.amount) === null || moneyCents(l.amount)! > Math.round(l.available * 100),
    )
  )
    return 'مبلغ كل بند يجب أن يكون موجبًا وبمنزلتين عشريتين ولا يتجاوز المتاح.';
  return null;
}
export function cashError(e: unknown): string {
  if (e instanceof HttpErrorResponse) {
    if (e.status === 412) return 'البيانات اتغيّرت. أعد القراءة وراجع المبالغ قبل إجراء جديد.';
    if (e.status === 409)
      return 'الحالة أو المبلغ أو الطرف لا يسمح بالعملية؛ راجع الرصيد والعهدة الحالية.';
    if (e.status === 403) return 'لا توجد الصلاحيات المطلوبة أو الفرع خارج نطاق حسابك.';
    if (e.status === 404) return 'البيانات غير موجودة ضمن نطاق حسابك.';
    if (e.status === 0 || e.status >= 500)
      return 'نتيجة الطلب غير مؤكدة. راجع السجل أو أعد التحقق بنفس الطلب المحفوظ.';
    if (e.status === 400 || e.status === 428) return 'راجع المبلغ والبيانات ونسخة السجل المطلوبة.';
  }
  return 'تعذر إتمام العملية. أعد قراءة السجل وراجع البيانات.';
}
export function uncertain(e: unknown) {
  return !(e instanceof HttpErrorResponse) || e.status === 0 || e.status >= 500;
}
export function version(tag: string | null) {
  if (!tag || !/^"[0-9a-fA-F]{16}"$/.test(tag)) throw new Error('Missing resource version');
  return tag;
}
@Injectable({ providedIn: 'root' })
export class CashApi {
  private http = inject(HttpClient);
  balance(id: number) {
    return this.http.get<Balance>(`/api/v1/shipments/${id}/collections`);
  }
  charge(id: number) {
    return this.http.get<Charge>(`/api/v1/shipments/${id}/shipping-fees`);
  }
  collect(
    row: VersionedShipment,
    body: {
      amount: number;
      deliveryAttemptId: number;
      requestId: string;
      referenceNo: string | null;
    },
  ) {
    return this.http.post(
      `/api/v1/shipments/${row.shipment.id}/collections`,
      {
        amount: body.amount,
        deliveryAttemptId: body.deliveryAttemptId,
        requestId: body.requestId,
        referenceNo: body.referenceNo,
      },
      { headers: { 'If-Match': version(row.etag) } },
    );
  }
  collectFee(
    row: VersionedShipment,
    body: { amount: number; requestId: string; referenceNo: string | null },
  ) {
    return this.http.post(
      `/api/v1/shipments/${row.shipment.id}/shipping-fees`,
      { amount: body.amount, requestId: body.requestId, referenceNo: body.referenceNo },
      { headers: { 'If-Match': version(row.etag) } },
    );
  }
  list(page: number, status: string) {
    return this.http.get<Page<Handover>>('/api/v1/cash-handovers', {
      params: { page, pageSize: 25, ...(status ? { status } : {}) },
    });
  }
  detail(id: number) {
    return this.http
      .get<HandoverDetails>(`/api/v1/cash-handovers/${id}`, { observe: 'response' })
      .pipe(
        map((r) => {
          if (!r.body) throw new Error('Missing handover');
          return { details: r.body, etag: version(r.headers.get('ETag')) };
        }),
      );
  }
  create(body: HandoverRequest) {
    return this.http
      .post<HandoverDetails>('/api/v1/cash-handovers', body, { observe: 'response' })
      .pipe(
        map((r) => {
          if (!r.body) throw new Error('Missing handover');
          return { details: r.body, etag: version(r.headers.get('ETag')) };
        }),
      );
  }
  transition(id: number, etag: string, action: 'submit' | 'confirm', amount?: number) {
    return this.http
      .patch<HandoverDetails>(
        `/api/v1/cash-handovers/${id}/${action}`,
        action === 'confirm' ? { amount } : null,
        { headers: { 'If-Match': version(etag) }, observe: 'response' },
      )
      .pipe(
        map((r) => {
          if (!r.body) throw new Error('Missing handover');
          return { details: r.body, etag: version(r.headers.get('ETag')) };
        }),
      );
  }
}
