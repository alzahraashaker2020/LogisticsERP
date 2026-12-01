import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import {Component,DestroyRef,inject,input,output,signal} from '@angular/core';
import {FormsModule} from '@angular/forms';
import {RouterLink} from '@angular/router';
import {DecimalPipe} from '@angular/common';
import {firstValueFrom,forkJoin,of} from 'rxjs';
import {Auth} from '../core/auth';
import {Operations} from '../core/operations';
import {downloadMasterFile,masterError} from '../core/master-data';
import {ShipmentExcel,ShipmentExcelKind,ShipmentExcelPreview,ShipmentExcelOutcome} from '../core/shipment-excel';
interface Branch{branchId:number;name:string;isActive:boolean;}
interface Governor{governorateId:number;nameAr:string;nameEn:string;isActive:boolean;}
interface Area{areaId:number;governorateId:number;nameAr:string;nameEn:string;isActive:boolean;}
interface Merchant{id:number;name:string;code:string;isActive:boolean;}
@Component({selector:'app-shipment-excel',imports:[FormsModule,RouterLink,DecimalPipe],template:`
 @if(canUse()) {<section class="panel detail-card" aria-label="Excel عمليات الشحن"><h2>{{title()}} باستخدام Excel</h2>
 <p>نزّل القالب، املأه ثم تحقق ونفذ الصفوف السليمة. الحد الأقصى 100 شحنة و8 ميجابايت. العملية المطابقة لا تتكرر؛ الصفوف التي تغيرت أو بها مشكلة تظهر في ملف غير المنفذ.</p>
 @if(kind()==='creation'){<p>رقم طلب التاجر مطلوب لمنع تكرار الشحنة. ملف الإنشاء لا يعدل شحنة موجودة، ورسوم الشحن تثبت وقت الإنشاء.</p>}
 @else {<div class="operation-form-grid">
 <label>فرع قالب Excel<select aria-label="فرع قالب Excel" [(ngModel)]="branchId" [disabled]="locked()"><option [ngValue]="0">كل الفروع المسموحة</option>@for(b of branches();track b.branchId){<option [ngValue]="b.branchId">{{b.name}}</option>}</select></label>
 @if(auth.has('CORE_GEOGRAPHY_READ')){<label>محافظة قالب Excel<select aria-label="محافظة قالب Excel" [(ngModel)]="governorateId" (ngModelChange)="areaId=0" [disabled]="locked()"><option [ngValue]="0">كل المحافظات</option>@for(g of governors();track g.governorateId){<option [ngValue]="g.governorateId">{{g.nameAr||g.nameEn}}</option>}</select></label>
 <label>منطقة قالب Excel<select aria-label="منطقة قالب Excel" [(ngModel)]="areaId" [disabled]="locked()"><option [ngValue]="0">كل المناطق</option>@for(a of visibleAreas();track a.areaId){<option [ngValue]="a.areaId">{{a.nameAr||a.nameEn}}</option>}</select></label>}
 @if(auth.has('PARTY_MERCHANTS_READ')){<label>تاجر قالب Excel<select aria-label="تاجر قالب Excel" [(ngModel)]="merchantId" [disabled]="locked()"><option [ngValue]="0">كل التجار</option>@for(m of merchants();track m.id){<option [ngValue]="m.id">{{m.code}} — {{m.name}}</option>}</select></label>}
 </div><p>قالب الشحنات الجاهزة يشمل الحالة المناسبة للعملية والفلاتر المختارة فقط؛ احتفظ بمعرف الشحنة ونسختها.</p>}
 <div class="operation-actions"><button class="button secondary" (click)="template(false)" [disabled]="locked()||kind()!=='creation'&&!canExport()">{{kind()==='creation'?'تنزيل قالب إنشاء الشحنات':'تنزيل قالب الشحنات الجاهزة'}}</button>@if(kind()!=='creation'){<button class="button secondary" (click)="template(true)" [disabled]="locked()||!canImport()">تنزيل قالب شحنات فارغ</button>}</div>
 <label>ملف عمليات الشحن<input type="file" accept=".xlsx" aria-label="ملف عمليات الشحن" (change)="fileChanged($event)" [disabled]="locked()||!canImport()" /></label>
 @if(error()){<p class="notice danger" role="alert">{{error()}}</p>}
 <button class="button secondary" (click)="verify()" [disabled]="locked()||!file||!canImport()">التحقق من ملف الشحنات</button>
 @if(preview()){<p role="status">نتيجة التحقق: جاهز {{readyCount()}}، مطابق {{previewCount('UNCHANGED')}}، مرفوض {{previewCount('ERROR')}}.</p>
 <div class="table-wrap"><table><thead><tr><th>الصف</th><th>الشحنة / طلب التاجر</th><th>النتيجة</th><th>الرسوم المثبتة عند التنفيذ</th><th>التوضيح</th></tr></thead><tbody>@for(row of preview()!.rows;track row.input.row){<tr><td>{{row.input.row}}</td><td>{{row.trackingNo||row.input.values['tracking']||row.input.values['orderNo']}}</td><td>{{label(row.status)}}</td><td>{{row.fee===null?'—':(row.fee|number:'1.2-2')}}</td><td>{{row.message||'جاهز للتنفيذ'}}</td></tr>}</tbody></table></div>
 <button class="button primary" (click)="commit()" [disabled]="locked() || (!!outcome()&&!uncertain())">{{uncertain()?'إعادة تأكيد نفس الطلب':'تنفيذ الصفوف السليمة'}}</button>}
 @if(outcome()){ @if(printTracking()){<a class="button secondary" routerLink="/shipment-print" [queryParams]="{tracking:printTracking()}">طباعة QR والبوالص للشحنات المنفذة</a>}<p role="status">نتيجة التنفيذ: نُفذ {{resultCount('SAVED')}}، مطابق {{resultCount('UNCHANGED')}}، لم يُنفذ {{resultCount('ERROR')}}، غير مؤكد {{resultCount('UNKNOWN')}}.</p>
 <div class="table-wrap"><table><thead><tr><th>الصف</th><th>الشحنة</th><th>النتيجة</th><th>التوضيح</th></tr></thead><tbody>@for(row of outcome()!.rows;track row.row){<tr><td>{{row.row}}</td><td>@if(row.id){<a [routerLink]="['/shipments',row.id]">{{row.trackingNo||row.id}}</a>}@else{—}</td><td>{{label(row.status)}}</td><td>{{row.message}}</td></tr>}</tbody></table></div>
 @if(outcome()!.errorsToken){<button class="button secondary" (click)="errorsFile()" [disabled]="locked()">تنزيل الصفوف غير المنفذة</button><p>هذه الصفوف لم تُنفذ أو نتيجتها غير مؤكدة. صححها وأعد التحقق؛ الصفوف المنفذة غير موجودة في الملف.</p>}}
 </section>}`})
export class ShipmentExcelPanel {
 kind=input.required<ShipmentExcelKind>();disabled=input(false);busyChange=output<boolean>();executed=output<void>();auth=inject(Auth);private api=inject(ShipmentExcel);private operations=inject(Operations);private destroy=inject(DestroyRef);
 busy=signal(false);error=signal('');preview=signal<ShipmentExcelPreview|null>(null);outcome=signal<ShipmentExcelOutcome|null>(null);uncertain=signal(false);file:File|null=null;
 branches=signal<Branch[]>([]);governors=signal<Governor[]>([]);areas=signal<Area[]>([]);merchants=signal<Merchant[]>([]);branchId=0;governorateId=0;areaId=0;merchantId=0;
 constructor(){forkJoin({branches:this.auth.has('CORE_BRANCHES_READ')?this.operations.all<Branch>('/api/v1/core/branches'):of([]),governors:this.auth.has('CORE_GEOGRAPHY_READ')?this.operations.all<Governor>('/api/v1/core/governorates'):of([]),areas:this.auth.has('CORE_GEOGRAPHY_READ')?this.operations.all<Area>('/api/v1/core/areas'):of([]),merchants:this.auth.has('PARTY_MERCHANTS_READ')?this.operations.all<Merchant>('/api/v1/parties/merchants'):of([])}).pipe(takeUntilDestroyed(this.destroy)).subscribe({next:r=>{this.branches.set(r.branches.filter(x=>x.isActive));this.governors.set(r.governors.filter(x=>x.isActive));this.areas.set(r.areas.filter(x=>x.isActive));this.merchants.set(r.merchants.filter(x=>x.isActive));},error:()=>this.error.set('تعذر تحميل فلاتر القالب؛ أعد فتح الشاشة.')});}
 canExport(){return this.auth.has(({creation:'OPS_SHIPMENTS',receiving:'OPS_RECEIVING',sorting:'OPS_SORTING',assignment:'OPS_ASSIGNMENTS'})[this.kind()]+'_EXPORT');}
 canImport(){return this.canUse(true);}
 canUse(requireImport=false){const codes=this.kind()==='creation'?['OPS_SHIPMENTS_CREATE','PARTY_MERCHANTS_READ','CORE_GEOGRAPHY_READ']:this.kind()==='assignment'?['OPS_ASSIGNMENTS_CREATE']:['CORE_WAREHOUSES_READ',this.kind()==='receiving'?'OPS_SHIPMENTS_RECEIVE':'OPS_SORTING_CREATE'];return this.auth.has('OPS_SHIPMENTS_READ')&&this.auth.has('CORE_BRANCHES_READ')&&((!requireImport&&this.kind()!=='creation'&&this.canExport()&&codes.filter(c=>c.endsWith('_READ')).every(c=>this.auth.has(c)))||(this.auth.has(({creation:'OPS_SHIPMENTS',receiving:'OPS_RECEIVING',sorting:'OPS_SORTING',assignment:'OPS_ASSIGNMENTS'})[this.kind()]+'_IMPORT')&&codes.every(c=>this.auth.has(c))))&&(this.kind()!=='assignment'||this.auth.has('PARTY_COURIERS_READ')||this.auth.has('PARTY_AGENTS_READ'));}
 title(){return ({creation:'إنشاء الشحنات',receiving:'استلام الشحنات',sorting:'فرز الشحنات',assignment:'إسناد الشحنات'})[this.kind()];}
 visibleAreas(){return this.areas().filter(a=>!this.governorateId||a.governorateId===this.governorateId);}
 locked(){return this.busy()||this.disabled();}private working(value:boolean){this.busy.set(value);this.busyChange.emit(value);}
 printTracking(){return (this.outcome()?.rows||[]).filter(r=>['SAVED','UNCHANGED'].includes(r.status)&&r.trackingNo).map(r=>r.trackingNo).join('\n');}
 label(status:string){return ({CREATE:'إنشاء',RECEIVE:'استلام',SORT:'فرز',ASSIGN:'إسناد',UNCHANGED:'مطابق',ERROR:'مرفوض',SAVED:'نُفذ',UNKNOWN:'غير مؤكد'} as Record<string,string>)[status]||status;}
 previewCount(s:string){return this.preview()?.rows.filter(r=>r.status===s).length||0;}readyCount(){return this.preview()?.rows.filter(r=>!['ERROR','UNCHANGED'].includes(r.status)).length||0;}resultCount(s:string){return this.outcome()?.rows.filter(r=>r.status===s).length||0;}
 fileChanged(event:Event){if(this.locked())return;this.file=(event.target as HTMLInputElement).files?.[0]||null;this.preview.set(null);this.outcome.set(null);this.uncertain.set(false);this.error.set('');}
 async template(empty:boolean){if(this.locked())return;this.working(true);this.error.set('');try{downloadMasterFile(await firstValueFrom(this.api.template(this.kind(),empty,{branchId:this.branchId,governorateId:this.governorateId,areaId:this.areaId,merchantId:this.merchantId})),this.kind()+'-shipments.xlsx');}catch(e){this.error.set(masterError(e));}finally{this.working(false);}}
 async verify(){if(!this.canImport()||this.locked()||!this.file)return;if(!this.file.name.toLowerCase().endsWith('.xlsx')||!this.file.size||this.file.size>8_000_000){this.error.set('اختر .xlsx بحد أقصى 8 ميجابايت.');return;}this.working(true);this.error.set('');this.preview.set(null);this.outcome.set(null);this.uncertain.set(false);try{this.preview.set(await firstValueFrom(this.api.verify(this.kind(),this.file)));}catch(e){this.error.set(masterError(e));}finally{this.working(false);}}
 async commit(){const p=this.preview();if(!p||!this.canImport()||this.locked()||(this.outcome()&&!this.uncertain()))return;this.working(true);this.error.set('');try{const result=await firstValueFrom(this.api.save(this.kind(),p.token));this.outcome.set(result);this.uncertain.set(result.rows.some(r=>r.status==='UNKNOWN'));this.executed.emit();}catch(e){this.uncertain.set(true);this.error.set(masterError(e,true));}finally{this.working(false);}}
 async errorsFile(){const token=this.outcome()?.errorsToken;if(!token||this.locked())return;this.working(true);try{downloadMasterFile(await firstValueFrom(this.api.errors(this.kind(),token)),this.kind()+'-not-executed.xlsx');}catch(e){this.error.set(masterError(e));}finally{this.working(false);}}
}

