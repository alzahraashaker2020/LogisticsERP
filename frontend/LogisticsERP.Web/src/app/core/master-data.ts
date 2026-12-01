import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
export interface MasterField {
  key: string;
  label: string;
  maxLength: number;
  required: boolean;
  type: string;
}
export interface MasterDefinition {
  kind: string;
  label: string;
  readPermission: string;
  managePermission: string;
  fields: MasterField[];
}
export interface MasterRecord {
  id: number;
  values: Record<string, string>;
  version: string;
}
export interface MasterOption {
  value: string;
  label: string;
  isActive: boolean;
}
export interface MasterSnapshot {
  records: MasterRecord[];
  branches: MasterOption[];
  coverage: MasterOption[];
}
export interface MasterPreview {
  token: string;
  rows: {
    input: { row: number; values: Record<string, string> };
    values: Record<string, string>;
    status: string;
    message?: string;
  }[];
}
export interface MasterResult {
  row: number;
  status: string;
  message?: string;
  id?: number;
}
export interface MasterOutcome {
  rows: MasterResult[];
  errorsToken?: string;
}
export interface MasterManual {
  values: Record<string, string>;
  requestId: string;
  id?: number;
  version?: string;
}
export const masterPages = [
  { kind: 'branches', label: 'الفروع', permission: 'CORE_BRANCHES_READ' },
  { kind: 'warehouses', label: 'المخازن', permission: 'CORE_WAREHOUSES_READ' },
  { kind: 'merchants', label: 'التجار', permission: 'PARTY_MERCHANTS_READ' },
  { kind: 'couriers', label: 'المندوبون', permission: 'PARTY_COURIERS_READ' },
  { kind: 'agents', label: 'الوكلاء', permission: 'PARTY_AGENTS_READ' },
];
export const masterStatus: Record<string, string> = {
  NEW: 'إضافة جديدة',
  UPDATE: 'تعديل',
  CREATED: 'تمت الإضافة',
  UPDATED: 'تم التعديل',
  UNCHANGED: 'بدون تغيير',
  DUPLICATE: 'مكرر مطابق داخل الملف',
  ERROR: 'لم يتم الحفظ',
  UNKNOWN: 'النتيجة غير مؤكدة؛ أعد نفس الطلب',
};
export function masterError(error: unknown, saving = false) {
  if (error instanceof HttpErrorResponse)
    return error.status === 0 || error.status >= 500
      ? saving
        ? 'تعذر تأكيد الحفظ. أعد نفس الطلب قبل تنفيذ إجراء آخر.'
        : 'تعذر الاتصال بالخدمة. حاول مرة أخرى.'
      : error.error?.title || error.error?.message || 'راجع البيانات والصلاحيات.';
  return 'تعذر إتمام الطلب.';
}
@Injectable({ providedIn: 'root' })
export class MasterData {
  private http = inject(HttpClient);
  private url(kind: string) {
    return '/api/v1/master-data/' + kind;
  }
  all(kind: string) {
    return this.http.get<{ definition: MasterDefinition; snapshot: MasterSnapshot }>(
      this.url(kind),
    );
  }
  template(kind: string, params: Record<string, string> = {}) {
    return this.http.get(this.url(kind) + '/template', { params, responseType: 'blob' });
  }
  verify(kind: string, file: File) {
    const form = new FormData();
    form.append('file', file);
    return this.http.post<MasterPreview>(this.url(kind) + '/verify', form);
  }
  import(kind: string, token: string) {
    return this.http.post<MasterOutcome>(this.url(kind) + '/import', { token });
  }
  errors(kind: string, token: string) {
    return this.http.post(this.url(kind) + '/errors', { token }, { responseType: 'blob' });
  }
  save(kind: string, request: MasterManual) {
    return this.http.post<MasterResult>(this.url(kind) + '/save', request);
  }
}
export function downloadMasterFile(blob: Blob, name: string) {
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = name;
  link.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
