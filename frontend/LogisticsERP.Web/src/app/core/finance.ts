import { inject, Injectable } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { moneyCents } from './cash';
import { Operations } from './operations';
export type FinanceKind = 'settlements' | 'payments';
export interface Source {
  sourceType: string;
  sourceId: number;
  shipmentId: number;
  availableAmount: number;
  eligibleAt: string;
}
export interface Account {
  id: number;
  partyType: string;
  merchantId?: number;
  courierId?: number;
  agentId?: number;
  status: string;
  isActive: boolean;
  balance?: number;
  availableSources?: Source[];
}
export interface FinanceRecord {
  id: number;
  accountId: number;
  number: string;
  status: string;
  grossAmount?: number;
  shippingFeeDeduction?: number;
  netAmount?: number;
  unpaidAmount?: number;
  paidAmount?: number;
  reservedPaymentAmount?: number;
  amount?: number;
  method?: string;
  reference?: string;
  periodFrom?: string;
  periodTo?: string;
  reversalOfPaymentId?: number;
  reversalPaymentId?: number;
  lines?: { shipmentId?: number; settlementId?: number; type?: string; amount: number }[];
  history?: {
    status: string;
    action?: string;
    reason?: string;
    evidence?: string;
    occurredAt: string;
  }[];
}
export interface VersionedFinance {
  record: FinanceRecord;
  etag: string;
}
export const financePermissions = [
  'FIN_ACCOUNTS_READ',
  'FIN_SETTLEMENTS_READ',
  'FIN_SETTLEMENTS_CREATE',
  'FIN_SETTLEMENTS_APPROVE',
  'FIN_SETTLEMENTS_CANCEL',
  'FIN_PAYMENTS_READ',
  'FIN_PAYMENTS_CREATE',
  'FIN_PAYMENTS_CONFIRM',
  'FIN_PAYMENTS_CANCEL',
  'FIN_PAYMENTS_REVERSE',
];
export function financeEligible(kind: FinanceKind, action: string, r: FinanceRecord): boolean {
  if (kind === 'settlements')
    return action === 'approve'
      ? r.status === 'DRAFT'
      : action === 'cancel' &&
          ['DRAFT', 'APPROVED'].includes(r.status) &&
          !r.paidAmount &&
          !r.reservedPaymentAmount;
  return action === 'confirm' || action === 'cancel'
    ? r.status === 'DRAFT' && !r.reversalOfPaymentId
    : action === 'reverse' &&
        r.status === 'CONFIRMED' &&
        !r.reversalOfPaymentId &&
        !r.reversalPaymentId;
}
export function paymentAvailable(r: FinanceRecord) {
  return Math.max(0, Math.round(((r.unpaidAmount ?? 0) - (r.reservedPaymentAmount ?? 0)) * 100));
}
export function paymentLines(
  records: { record: FinanceRecord; amount: string }[],
  accountId: number,
) {
  if (
    !records.length ||
    records.length > 100 ||
    new Set(records.map((x) => x.record.id)).size !== records.length
  )
    throw new Error('اختر من تسوية واحدة إلى ١٠٠ تسوية بدون تكرار.');
  const lines = records.map(({ record: r, amount }) => {
    const cents = moneyCents(amount);
    if (
      r.accountId !== accountId ||
      !['APPROVED', 'PARTIALLY_PAID'].includes(r.status) ||
      cents === null ||
      cents <= 0 ||
      cents > paymentAvailable(r)
    )
      throw new Error('راجع الطرف وحالة التسوية والمبلغ المتاح بعد حجز مسودات الدفع.');
    return { settlementId: r.id, amount: cents / 100 };
  });
  if (!Number.isSafeInteger(lines.reduce((n, l) => n + Math.round(l.amount * 100), 0)))
    throw new Error('إجمالي الدفع تجاوز الحد المسموح.');
  return lines;
}
export function financeError(e: unknown) {
  if (e instanceof HttpErrorResponse) {
    if (e.status === 412) return 'السجل اتغير. حدّثه وراجع البيانات قبل إعادة الإجراء.';
    if (e.status === 409) return 'الحالة أو الرصيد المتاح اتغير؛ راجع التفاصيل والحجوزات أولًا.';
    if (e.status === 403) return 'لا توجد صلاحية أو نطاق فرع يسمح بالإجراء.';
    if (e.status === 400) return 'راجع المبلغ والفترة والمرجع والاختيارات.';
    if (e.status === 0 || e.status >= 500)
      return 'نتيجة الطلب غير مؤكدة. استخدم التحقق بنفس الطلب قبل إنشاء طلب جديد.';
  }
  return e instanceof Error ? e.message : 'تعذر تحميل البيانات المالية.';
}
export function uncertainFinance(e: unknown) {
  return e instanceof HttpErrorResponse && (e.status === 0 || e.status >= 500);
}
@Injectable({ providedIn: 'root' })
export class FinanceApi {
  private http = inject(HttpClient);
  private ops = inject(Operations);
  all<T>(kind: string) {
    return firstValueFrom(this.ops.all<T>('/api/v1/finance/' + kind));
  }
  account(id: number) {
    return firstValueFrom(this.http.get<Account>('/api/v1/finance/accounts/' + id));
  }
  async read(kind: FinanceKind, id: number): Promise<VersionedFinance> {
    const r = await firstValueFrom(
      this.http.get<FinanceRecord>(`/api/v1/finance/${kind}/${id}`, { observe: 'response' }),
    );
    const tag = r.headers.get('ETag');
    if (!r.body || !tag || !/^"[a-fA-F0-9]{16}"$/.test(tag))
      throw new Error('نسخة السجل غير متاحة؛ أعد القراءة.');
    return { record: r.body, etag: tag };
  }
  create(kind: FinanceKind, body: object) {
    return firstValueFrom(this.http.post<FinanceRecord>('/api/v1/finance/' + kind, body));
  }
  transition(kind: FinanceKind, v: VersionedFinance, action: string, reason: string) {
    return firstValueFrom(
      this.http.patch<FinanceRecord>(
        `/api/v1/finance/${kind}/${v.record.id}/${action}`,
        { reason },
        { headers: { 'If-Match': v.etag } },
      ),
    );
  }
}
