import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { CanActivateFn, Router } from '@angular/router';
import { Auth } from './auth';
export const pricingGuard: CanActivateFn = route => {
  const auth = inject(Auth), kind = route.data['kind'];
  const config = pricingPages.find(x => x.kind === kind);
  return (!!config && !!auth.user()?.branchAccess?.allBranches && auth.has('CORE_GEOGRAPHY_READ') && auth.has('PRICE_' + config.code + '_READ') && (kind === 'couriers' || auth.has('PARTY_' + config.code + '_READ'))) || inject(Router).createUrlTree(['/access-denied']);
};
export const pricingPages = [
  { kind: 'merchants', label: 'تسعير التاجر', code: 'MERCHANTS' },
  { kind: 'agents', label: 'تسعير الوكيل', code: 'AGENTS' },
  { kind: 'couriers', label: 'تسعير المندوب', code: 'COURIERS' },
];
export interface Price {
  id: number; ownerId: number; governorateId: number; areaId: number; fee: number;
  effectiveFrom: string; effectiveTo: string | null; versionNo: number;
  isActive: boolean; rowVersion: string;
}
export interface PriceInput {
  governorateId: number; areaId: number; fee: number; effectiveFrom: string;
  effectiveTo: string | null; replacePriceId?: number; replaceETag?: string;
}
export function pricingUrl(kind: string, owner: number) {
  if (!pricingPages.some(x => x.kind === kind)) throw new Error('Invalid price kind');
  if (kind !== 'couriers' && (!Number.isSafeInteger(owner) || owner <= 0)) throw new Error('Owner required');
  return '/api/v1/pricing/' + kind + (kind === 'couriers' ? '' : '/' + owner);
}
export function pricePeriod(from: string, to: string, fee: number) {
  const start = new Date(from), end = to ? new Date(to) : null;
  if (!Number.isFinite(start.getTime()) || (end && (!Number.isFinite(end.getTime()) || end <= start)) || !Number.isFinite(fee) || fee < 0 || fee > 999999999999 || Math.abs(fee * 100 - Math.round(fee * 100)) > 0.0001)
    throw new Error('راجع قيمة الرسوم وفترة السعر؛ النهاية يجب أن تكون بعد البداية.');
  return { fee, effectiveFrom: start.toISOString(), effectiveTo: end?.toISOString() ?? null };
}
export function priceError(error: unknown) {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 409) return 'تداخل مع فترة سعر موجودة أو جهة غير نشطة. راجع الأسعار.';
    if (error.status === 412) return 'السعر اتغيّر؛ أعد تحميل الأسعار قبل المحاولة.';
    if (error.status === 0 || error.status >= 500) return 'تعذر تأكيد الحفظ؛ أعد تحميل الأسعار وراجع المنطقة قبل إعادة المحاولة.';
    if (error.status === 403) return 'لا توجد صلاحية للتسعير.';
  }
  return 'راجع المنطقة والرسوم والتاريخ وصلاحيات الحساب.';
}
@Injectable({ providedIn: 'root' })
export class Pricing {
  private http = inject(HttpClient);
  template(kind:string,owner:number,empty:boolean){return this.http.get(pricingUrl(kind,owner)+'/excel/template?empty='+empty,{responseType:'blob'});}
  verify(kind:string,owner:number,file:File){const form=new FormData();form.append('file',file);return this.http.post<PricingPreview>(pricingUrl(kind,owner)+'/excel/verify',form);}
  importExcel(kind:string,owner:number,token:string){return this.http.post<PricingOutcome>(pricingUrl(kind,owner)+'/excel/import',{token});}
  errorsExcel(kind:string,owner:number,token:string){return this.http.post(pricingUrl(kind,owner)+'/excel/errors',{token},{responseType:'blob'});}
  coverage(kind: string, owner: number) {
    return this.http.get<{ governorateId: number; areaId: number | null; isActive: boolean }[]>('/api/v1/parties/' + kind + '/' + owner + '/coverage', { observe: 'response' });
  }
  saveCoverage(kind: string, owner: number, values: string[], etag: string) {
    return this.http.put('/api/v1/parties/' + kind + '/' + owner + '/coverage', { items: values.map(value => { const [g,a] = value.split('/'); return { governorateId: Number(g), areaId: a === '*' ? null : Number(a), isActive: true }; }) }, { headers: { 'If-Match': etag } });
  }
  create(kind: string, owner: number, input: PriceInput) {
    return this.http.post<Price>(pricingUrl(kind, owner), input);
  }
  close(kind: string, owner: number, price: Price, effectiveTo: string) {
    return this.http.patch<Price>(pricingUrl(kind, owner) + '/' + price.id + '/close', { effectiveTo }, { headers: { 'If-Match': '"' + price.rowVersion + '"' } });
  }
}
export interface PricingPreview {token:string;rows:{input:{row:number;values:Record<string,string>};status:string;message:string|null}[];}
export interface PricingOutcome {rows:{row:number;status:string;message:string|null;id:number|null}[];errorsToken:string|null;}
