import { inject, Injectable } from '@angular/core';
import { HttpClient, HttpErrorResponse, HttpResponse } from '@angular/common/http';
import { Observable, expand, EMPTY, map, reduce, switchMap, throwError } from 'rxjs';
import { Page, Shipment } from './models';
export interface Option {
  id: number;
  name: string;
  isActive?: boolean;
}
export interface Warehouse {
  warehouseId: number;
  branchId: number;
  name: string;
  isDefault: boolean;
  isActive: boolean;
}
export interface VersionedShipment {
  shipment: Shipment;
  etag: string;
}
export interface SortingOutcome {
  batch: { id: number; batchNo: string } | null;
  acceptedShipmentIds: number[];
  rejected: { shipmentId: number; reason: string; outcome: string }[];
  acceptedCount: number;
  rejectedCount: number;
}
export function requireVersion(response: HttpResponse<Shipment>): VersionedShipment {
  const etag = response.headers.get('ETag');
  if (!response.body || !etag || !/^"[0-9a-fA-F]{16}"$/.test(etag))
    throw new Error('Shipment version missing');
  return { shipment: response.body, etag };
}
export function operationError(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 412)
      return 'الشحنة اتغيّرت. أعد قراءتها وراجع بياناتها قبل إعادة المحاولة.';
    if (error.status === 428) return 'نسخة الشحنة مطلوبة. أعد قراءة بياناتها.';
    if (error.status === 409)
      return 'العملية غير متاحة بالحالة الحالية أو بيانات الربط والتسعير غير مكتملة.';
    if (error.status === 404) return 'الشحنة أو المخزن غير موجود ضمن نطاق حسابك.';
    if (error.status === 403) return 'لا توجد صلاحية أو ربط فرع نشط لتنفيذ العملية.';
    if (error.status === 0 || error.status >= 500)
      return 'تعذر تأكيد نتيجة الطلب. راجع حالة الشحنة قبل إعادة المحاولة.';
    if (error.status === 400) return 'راجع البيانات والحقول المطلوبة.';
  }
  return 'تعذر تنفيذ العملية. راجع البيانات وأعد المحاولة.';
}
export const sortingReasons: Record<string, string> = {
  NOT_FOUND: 'الشحنة غير موجودة ضمن نطاقك',
  INVALID_VERSION: 'نسخة الشحنة غير صالحة؛ أعد قراءتها',
  STALE_VERSION: 'الشحنة اتغيّرت؛ أعد قراءتها وراجعها',
  ALREADY_SORTED: 'الشحنة مفرزة بالفعل',
  NOT_RECEIVED: 'الشحنة لم تُستلم بعد',
  INVALID_STATE: 'حالة الشحنة لا تسمح بالفرز',
  WRONG_WAREHOUSE: 'الشحنة في مخزن أو فرع مختلف',
  INCONSISTENT_CUSTODY: 'العهدة الحالية لا تطابق المخزن المختار',
};
@Injectable({ providedIn: 'root' })
export class Operations {
  private http = inject(HttpClient);
  all<T>(path: string): Observable<T[]> {
    const separator = path.includes('?') ? '&' : '?';
    return this.http.get<Page<T>>(`${path}${separator}page=1&pageSize=100`).pipe(
      expand((p) =>
        p.page * p.pageSize < p.totalCount
          ? this.http.get<Page<T>>(`${path}${separator}page=${p.page + 1}&pageSize=100`)
          : EMPTY,
      ),
      map((p) => p.items),
      reduce((all, items) => all.concat(items), [] as T[]),
    );
  }
  detail(id: number) {
    return this.http
      .get<Shipment>(`/api/v1/shipments/${id}`, { observe: 'response' })
      .pipe(map(requireVersion));
  }
  find(tracking: string) {
    return this.http
      .get<Page<Shipment>>('/api/v1/shipments', { params: { search: tracking, pageSize: 100 } })
      .pipe(
        switchMap((p) => {
          const match = p.items.find((s) => s.trackingNo.toLowerCase() === tracking.toLowerCase());
          return match
            ? this.detail(match.id)
            : throwError(() => new HttpErrorResponse({ status: 404 }));
        }),
      );
  }
  receive(row: VersionedShipment, warehouseId: number, notes: string) {
    return this.http
      .patch<Shipment>(
        `/api/v1/shipments/${row.shipment.id}/receive`,
        { warehouseId, notes: notes.trim() || null },
        { headers: { 'If-Match': row.etag }, observe: 'response' },
      )
      .pipe(
        map((response) => {
          try {
            return requireVersion(response);
          } catch {
            throw new HttpErrorResponse({ status: 502 });
          }
        }),
      );
  }
  sort(rows: VersionedShipment[], warehouseId: number) {
    return this.http.post<SortingOutcome>('/api/v1/sorting/batches', {
      warehouseId,
      items: rows.map((r) => ({ shipmentId: r.shipment.id, eTag: r.etag })),
    });
  }
}
