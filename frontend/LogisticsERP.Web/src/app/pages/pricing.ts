import { Component, inject, signal, DestroyRef } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom, forkJoin } from 'rxjs';
import { Auth } from '../core/auth';
import { Operations } from '../core/operations';
import { Price, Pricing, PricingPreview, PricingOutcome, pricingPages, pricingUrl, pricePeriod, priceError } from '../core/pricing';
import { downloadMasterFile, masterError } from '../core/master-data';
import { MasterMultiSelect } from '../shared/master-multi-select';
interface Area { areaId: number; governorateId: number; code: string; nameAr?: string; nameEn: string; isActive: boolean; }
interface Governorate { governorateId: number; code: string; nameAr?: string; nameEn: string; isActive: boolean; }
interface Party { id: number; code: string; name: string; isActive: boolean; }
@Component({
  imports: [FormsModule, RouterLink, DatePipe, DecimalPipe, MasterMultiSelect],
  styles: [`.panel{padding:24px;margin-bottom:20px}.operation-form-grid{align-items:end}.operation-actions{gap:16px;margin-block:16px;flex-wrap:wrap}.notice{white-space:pre-line}label{display:flex;flex-direction:column;gap:8px;margin-block:12px}input[type=checkbox]{width:20px;min-height:20px;align-self:flex-start}app-master-multi-select{min-width:0;display:block;margin-block:12px}`],
  template: `
    <div class="page-heading"><div><p class="eyebrow">التغطية ورسوم الشحن</p><h1>{{ config.label }}</h1>
    <p>{{ kind === 'couriers' ? 'قيمة ثابتة لكل منطقة، تسري على جميع مندوبي الشركة.' : 'أسعار مستقلة لكل ' + (kind === 'merchants' ? 'تاجر' : 'وكيل') + ' حسب المنطقة.' }}</p></div></div>
    <div class="panel"><nav class="operation-actions">@for (item of pages; track item.kind) { @if (auth.has('PRICE_' + item.code + '_READ')) { <a [routerLink]="'/pricing/' + item.kind">{{ item.label }}</a> } }</nav>
    @if (kind !== 'couriers') { <label> {{ kind === 'merchants' ? 'التاجر' : 'الوكيل' }}<select aria-label="الجهة" [(ngModel)]="owner" (ngModelChange)="load()" [disabled]="busy()"><option [ngValue]="0">اختر الجهة</option>@for (p of parties(); track p.id) {<option [ngValue]="p.id">{{p.code}} — {{p.name}}{{p.isActive ? '' : ' (غير نشط)'}}</option>}</select></label> }
    <label>المحافظة<select aria-label="المحافظة" [(ngModel)]="governorate" [disabled]="busy()"><option [ngValue]="0">كل المحافظات</option>@for (g of governors(); track g.governorateId) {<option [ngValue]="g.governorateId">{{g.nameAr || g.nameEn}}</option>}</select></label>
    @if (auth.has('PARTY_' + config.code + '_READ') && auth.has('CORE_BRANCHES_READ')) { <p><a [routerLink]="'/master-data/' + kind">{{kind === 'merchants' ? 'إدارة التاجر وربطه بالفروع' : 'إدارة ' + (kind === 'agents' ? 'الوكيل' : 'المندوب') + ' وتغطية المحافظات والمناطق'}}</a></p> }
    @if (kind !== 'merchants') {<p class="notice">التغطية تُحدد لكل {{kind === 'agents' ? 'وكيل' : 'مندوب'}} من شاشة البيانات الأساسية. إضافة سعر لا تمنح تغطية تلقائيًا.</p>}
    @if (error()) {<p class="notice danger" role="alert">{{error()}}</p>}
    @if (canManage()) {<form (ngSubmit)="save()"><div class="operation-form-grid">
      <app-master-multi-select label="مناطق التسعير" [options]="areaOptions()" [selected]="selected" (selection)="selected=$event" [disabled]="busy()" />
      <label>الرسوم بالجنيه<input aria-label="الرسوم بالجنيه" name="fee" type="number" min="0" max="999999999999" step="0.01" required [(ngModel)]="fee" [disabled]="busy()" /></label>
      <label>بداية سريان السعر<input aria-label="بداية سريان السعر" name="from" type="datetime-local" required [(ngModel)]="from" [disabled]="busy()" /></label>
      <label>نهاية السريان (اختياري)<input aria-label="نهاية السريان" name="to" type="datetime-local" [(ngModel)]="to" [disabled]="busy()" /></label>
    </div><label><input type="checkbox" name="replace" [(ngModel)]="replace" [disabled]="busy()||!can('CLOSE')" />استبدال السعر المفتوح لكل منطقة عند بداية الفترة الجديدة</label>
    <p>التوقيت المحلي لجهازك. بداية الفترة مشمولة ونهايتها غير مشمولة. الاستبدال يبدأ في موعد مستقبلي ويحفظ تاريخ السعر السابق.</p>
    <button class="button primary" [disabled]="busy() || !selected.length || (kind !== 'couriers' && !owner)">حفظ أسعار المناطق المحددة</button></form>}
    <button class="button" (click)="load()" [disabled]="busy()">تحديث الأسعار</button>
    @if(can('IMPORT')||can('EXPORT')) {
      <section aria-label="استيراد أسعار Excel"><h2>استيراد أسعار Excel</h2>
      <p>القالب خاص بالجهة المختارة؛ أسعار المندوب موحدة للشركة. يتضمن المناطق للاختيار والأسعار الحالية. التواريخ UTC، والسعر المطابق لا يتكرر. تعديل السعر متاح قبل بدء سريانه؛ بعدها أضف فترة مستقبلية مع استبدال السعر المفتوح.</p>
      <button class="button" (click)="excelTemplate(false)" [disabled]="busy() || !can('EXPORT') || (kind !== 'couriers' && !owner)">تنزيل قالب الأسعار الحالية</button>
      <button class="button" (click)="excelTemplate(true)" [disabled]="busy() || !can('IMPORT') || (kind !== 'couriers' && !owner)">تنزيل قالب أسعار فارغ</button>
      <label>ملف أسعار Excel<input type="file" accept=".xlsx" aria-label="ملف أسعار Excel" (change)="excelFileChanged($event)" [disabled]="busy()" /></label>
      <button class="button" (click)="verifyExcel()" [disabled]="busy() || !can('IMPORT') || !excelFile || (kind !== 'couriers' && !owner)">التحقق من ملف الأسعار</button>
      @if(excelPreview()) {
       <p role="status">نتيجة التحقق: إضافة {{previewCount('CREATE')}}، تعديل {{previewCount('UPDATE')}}، مطابق {{previewCount('UNCHANGED')}}، مرفوض {{previewCount('ERROR')}}.</p>
       <div class="table-wrap"><table><thead><tr><th>الصف</th><th>المنطقة</th><th>الرسوم</th><th>النتيجة</th><th>التوضيح</th></tr></thead><tbody>
       @for(row of excelPreview()!.rows.slice(0,100);track row.input.row){<tr><td>{{row.input.row}}</td><td>{{row.input.values['area']}}</td><td>{{row.input.values['fee']}}</td><td>{{excelStatus(row.status)}}</td><td>{{row.message || 'جاهز للحفظ'}}</td></tr>}
       </tbody></table></div><p>تُعرض أول 100 نتيجة؛ الحفظ وملف الأخطاء يشملان كل الصفوف، بحد أقصى 2000.</p>
       <button class="button primary" (click)="commitExcel()" [disabled]="busy() || (!!excelOutcome() && !excelUncertain)">{{excelUncertain ? 'إعادة تأكيد نتيجة الحفظ' : 'حفظ الصفوف السليمة'}}</button>
      }
      @if(excelOutcome()) {<p role="status">نتيجة الحفظ: أضيف {{resultCount('CREATED')}}، عُدل {{resultCount('UPDATED')}}، مطابق {{resultCount('UNCHANGED')}}، لم يُحفظ {{resultCount('ERROR')}}، غير مؤكد {{resultCount('UNKNOWN')}}.</p>
       @if(excelOutcome()!.errorsToken){<button class="button" (click)="excelErrors()" [disabled]="busy()">تنزيل الصفوف غير المحفوظة</button><p>صحح هذه الصفوف وأعد رفع الملف؛ الصفوف المحفوظة ليست ضمن ملف الأخطاء.</p>}
      }
      </section>
    }
    @if (kind !== 'merchants' && auth.has('PARTY_' + config.code + '_READ')) {
      <h2>التغطية الفعلية</h2>
      <label>{{kind === 'couriers' ? 'المندوب لإدارة التغطية فقط (السعر موحد)' : 'الوكيل لإدارة التغطية'}}<select aria-label="صاحب التغطية" [(ngModel)]="coverageOwner" (ngModelChange)="loadCoverage()" [disabled]="busy()"><option [ngValue]="0">اختر الجهة</option>@for(p of parties(); track p.id) {<option [ngValue]="p.id">{{p.code}} — {{p.name}}</option>}</select></label>
      @if (coverageTag) {<app-master-multi-select label="محافظات ومناطق التغطية" [options]="coverageOptions()" [selected]="covered" (selection)="covered=$event" [disabled]="busy() || !auth.has('PARTY_' + config.code + '_COVERAGE')" />
      @if (auth.has('PARTY_' + config.code + '_COVERAGE')) {<button class="button" (click)="saveCoverage()" [disabled]="busy()">حفظ التغطية المختارة كاملة</button>}}
    }
    @if (outcomes().length) {<div aria-live="polite">@for (r of outcomes(); track r.areaId) {<p [class]="r.ok ? 'notice' : 'notice danger'">{{areaName(r.areaId)}}: {{r.message}}</p>}</div>}
    </div><div class="panel"><h2>فترات الأسعار</h2><p>الشحنات القائمة تحتفظ برسومها المثبتة. {{rows().length}} فترة سعر</p><div class="table-wrap"><table><thead><tr><th>المنطقة</th><th>الرسوم</th><th>من</th><th>إلى</th><th>الإصدار</th><th>الإجراء</th></tr></thead><tbody>
    @for (row of visible(); track row.id) {<tr><td>{{areaName(row.areaId)}}</td><td>{{row.fee | number:'1.2-2'}}</td><td>{{row.effectiveFrom | date:'short'}}</td><td>{{row.effectiveTo ? (row.effectiveTo | date:'short') : 'مفتوحة'}}</td><td>{{row.versionNo}}</td><td>@if (can('CLOSE') && row.isActive && !row.effectiveTo) {<button class="button" (click)="close(row)" [disabled]="busy() || !to">إغلاق عند تاريخ النهاية المدخل</button>}</td></tr>}
    @empty {<tr><td colspan="6">لا توجد أسعار لهذا الاختيار.</td></tr>}</tbody></table></div></div>
  `,
})
export class PricingPage {
  auth = inject(Auth); private operations = inject(Operations); private api = inject(Pricing);
  private destroy = inject(DestroyRef); kind = inject(ActivatedRoute).snapshot.data['kind'] as string;
  pages = pricingPages; config = pricingPages.find(x => x.kind === this.kind)!;
  parties = signal<Party[]>([]); areas = signal<Area[]>([]); governors = signal<Governorate[]>([]);
  rows = signal<Price[]>([]); busy = signal(false); error = signal('');
  outcomes = signal<{areaId: number; ok: boolean; message: string}[]>([]);
  owner = 0; governorate = 0; selected: string[] = []; fee = 0; from = ''; to = ''; replace = false;
  coverageOwner = 0; coverageTag = ''; covered: string[] = [];
  excelFile:File|null=null;excelPreview=signal<PricingPreview|null>(null);excelOutcome=signal<PricingOutcome|null>(null);excelUncertain=false;private excelOwner=0;
  excelStatus(s:string){return ({CREATE:'إضافة',UPDATE:'تعديل',UNCHANGED:'مطابق',ERROR:'مرفوض',UNKNOWN:'غير مؤكد',CREATED:'أضيف',UPDATED:'عُدل'} as Record<string,string>)[s]||s;}
  previewCount(s:string){return this.excelPreview()?.rows.filter(r=>r.status===s).length||0;}
  resultCount(s:string){return this.excelOutcome()?.rows.filter(r=>r.status===s).length||0;}
  excelFileChanged(e:Event){this.excelFile=(e.target as HTMLInputElement).files?.[0]||null;this.excelPreview.set(null);this.excelOutcome.set(null);this.excelUncertain=false;}
  async excelTemplate(empty:boolean){if(this.busy()||!this.can(empty?'IMPORT':'EXPORT'))return;this.busy.set(true);this.error.set('');try{downloadMasterFile(await firstValueFrom(this.api.template(this.kind,this.owner,empty)),this.kind+'-prices.xlsx');}catch(e){this.error.set(masterError(e));}finally{this.busy.set(false);}}
  async verifyExcel(){if(this.busy()||!this.can('IMPORT')||!this.excelFile)return;if(!this.excelFile.name.toLowerCase().endsWith('.xlsx')||this.excelFile.size>8_000_000||!this.excelFile.size){this.error.set('اختر ملف .xlsx بحد أقصى 8 ميجابايت.');return;}this.busy.set(true);this.error.set('');this.excelPreview.set(null);this.excelOutcome.set(null);this.excelUncertain=false;this.excelOwner=this.owner;try{this.excelPreview.set(await firstValueFrom(this.api.verify(this.kind,this.owner,this.excelFile)));}catch(e){this.error.set(masterError(e));}finally{this.busy.set(false);}}
  async commitExcel(){const preview=this.excelPreview();if(this.busy()||!this.can('IMPORT')||!preview||(this.excelOutcome()&&!this.excelUncertain))return;if(this.owner!==this.excelOwner){this.error.set('الجهة اتغيرت؛ أعد التحقق من الملف للجهة المختارة.');return;}this.busy.set(true);this.error.set('');try{const outcome=await firstValueFrom(this.api.importExcel(this.kind,this.owner,preview.token));this.excelOutcome.set(outcome);this.excelUncertain=outcome.rows.some(r=>r.status==='UNKNOWN');}catch(e){this.error.set(masterError(e,true));this.excelUncertain=true;}finally{this.busy.set(false);}const message=this.error();await this.load();if(message)this.error.set(message);}
  async excelErrors(){const token=this.excelOutcome()?.errorsToken;if(!token||this.busy())return;this.busy.set(true);try{downloadMasterFile(await firstValueFrom(this.api.errorsExcel(this.kind,this.excelOwner,token)),this.kind+'-prices-not-saved.xlsx');}catch(e){this.error.set(masterError(e));}finally{this.busy.set(false);}}
  constructor() {
    this.busy.set(true);
    const requests = { areas: this.operations.all<Area>('/api/v1/core/areas'), governors: this.operations.all<Governorate>('/api/v1/core/governorates') };
    forkJoin(requests).pipe(takeUntilDestroyed(this.destroy)).subscribe({next: value => {
      this.areas.set(value.areas); this.governors.set(value.governors); this.busy.set(false);
      if (this.kind === 'couriers') this.load();
      if(this.auth.has('PARTY_' + this.config.code + '_READ')) this.operations.all<Party>('/api/v1/parties/' + this.kind).pipe(takeUntilDestroyed(this.destroy)).subscribe({next: p => this.parties.set(p), error: e => this.error.set(priceError(e))});
    }, error: e => {this.busy.set(false); this.error.set(priceError(e));}});
  }
  can(action:string){return this.auth.has('PRICE_'+this.config.code+'_'+action);}
  canManage() { return this.can('CREATE'); }
  coverageOptions() {
    return [...this.governors().map(g => ({value:g.governorateId+'/*',label:(g.nameAr||g.nameEn)+' — كل المناطق',isActive:g.isActive})), ...this.areas().map(a=>({value:a.governorateId+'/'+a.areaId,label:this.areaName(a.areaId),isActive:a.isActive && !!this.governors().find(g=>g.governorateId===a.governorateId)?.isActive}))];
  }
  async loadCoverage() {
    this.coverageTag = ''; this.covered = [];
    if(!this.coverageOwner || this.busy()) return;
    this.busy.set(true);this.error.set('');
    try { const r = await firstValueFrom(this.api.coverage(this.kind,this.coverageOwner)); this.coverageTag=r.headers.get('ETag')||''; this.covered=(r.body||[]).filter(x=>x.isActive).map(x=>x.governorateId+'/'+(x.areaId??'*')); }
    catch(e) {this.error.set(priceError(e));}finally {this.busy.set(false);}
  }
  async saveCoverage() {
    if(this.busy() || !this.coverageTag || !this.auth.has('PARTY_'+this.config.code+'_COVERAGE')) return;
    this.busy.set(true);this.error.set('');
    try {await firstValueFrom(this.api.saveCoverage(this.kind,this.coverageOwner,this.covered,this.coverageTag));}
    catch(e) {this.error.set(priceError(e));this.coverageTag='';}
    finally {this.busy.set(false);}
    if(this.coverageTag) await this.loadCoverage();
  }
  canLeave() { return !this.busy(); }
  areaName(id: number) { const a = this.areas().find(x => x.areaId === id); return a ? a.code + ' — ' + (a.nameAr || a.nameEn) : String(id); }
  areaOptions() { return this.areas().filter(a => !this.governorate || a.governorateId === this.governorate).map(a => ({value: String(a.areaId), label: this.areaName(a.areaId), isActive: a.isActive && !!this.governors().find(g => g.governorateId === a.governorateId)?.isActive})); }
  visible() { return this.rows().filter(r => !this.governorate || r.governorateId === this.governorate); }
  async load() {
    if (this.busy()) return;
    this.rows.set([]); this.error.set('');
    if (this.kind !== 'couriers' && !this.owner) return;
    this.busy.set(true);
    try { this.rows.set(await firstValueFrom(this.operations.all<Price>(pricingUrl(this.kind, this.owner)))); }
    catch (e) { this.error.set(priceError(e)); } finally { this.busy.set(false); }
  }
  async save() {
    if (this.busy() || !this.canManage() || !this.selected.length) return;
    this.error.set(''); this.outcomes.set([]);
    let period;
    try { period = pricePeriod(this.from, this.to, this.fee); if(this.replace && new Date(period.effectiveFrom).getTime() < Date.now()+60000) throw new Error('اختَر بداية مستقبلية للاستبدال بفارق دقيقة على الأقل.'); }
    catch(e) {this.error.set((e as Error).message);return;}
    const owner = this.owner, ids = [...new Set(this.selected.map(Number))];
    if (ids.length > 100) { this.error.set('الحد الأقصى 100 منطقة في الدفعة.'); return; }
    this.busy.set(true);
    try {
      for(const id of ids) {
        const area = this.areas().find(a => a.areaId === id);
        if(!area || !area.isActive) { this.outcomes.update(r => [...r,{areaId:id,ok:false,message:'منطقة غير نشطة.'}]); continue; }
        const previous = this.rows().filter(r => r.areaId === id && r.isActive && !r.effectiveTo);
        try {
          if(this.replace && previous.length > 1) throw new Error('توجد أسعار مفتوحة متعارضة؛ راجع الفترات.');
          const value = await firstValueFrom(this.api.create(this.kind, owner, {...period, areaId:id, governorateId:area.governorateId, ...(this.replace && previous.length === 1 ? {replacePriceId:previous[0].id,replaceETag:'"'+previous[0].rowVersion+'"'} : {})}));
          this.outcomes.update(r => [...r,{areaId:id,ok:true,message:'تم حفظ السعر، إصدار '+value.versionNo}]);
        } catch(e) { this.outcomes.update(r => [...r,{areaId:id,ok:false,message:e instanceof Error && !(e as any).status ? e.message : priceError(e)}]); }
      }
      const success = new Set(this.outcomes().filter(r=>r.ok).map(r=>String(r.areaId)));
      this.selected = this.selected.filter(id=>!success.has(id));
    } finally {this.busy.set(false); await this.load();}
  }
  async close(row: Price) {
    if(this.busy() || !this.can('CLOSE') || !this.to) return;
    const end = new Date(this.to);
    if(!Number.isFinite(end.getTime()) || end.getTime() < Date.now()+60000 || end <= new Date(row.effectiveFrom)) {this.error.set('النهاية يجب أن تكون مستقبلية وبعد بداية السعر.');return;}
    this.busy.set(true); this.error.set('');
    try {await firstValueFrom(this.api.close(this.kind,this.owner,row,end.toISOString()));} catch(e) {this.error.set(priceError(e)); this.busy.set(false);return;}
    this.busy.set(false); await this.load();
  }
}

