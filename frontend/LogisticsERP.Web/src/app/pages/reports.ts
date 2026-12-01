import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import {reportAction} from '../core/screen-actions';
import { Auth } from '../core/auth';
import { Branch, stageNames, statusNames } from '../core/models';
import { Operations } from '../core/operations';
import { Reports, ReportColumn, reportPages, reportLabels, canReadReport, reportError } from '../core/reports';
@Component({
 imports:[FormsModule,RouterLink,DatePipe,DecimalPipe],
 styles:[`.panel{padding:24px;margin-bottom:20px}.operation-actions{gap:14px;flex-wrap:wrap;margin-block:16px}.report-menu{display:grid;grid-template-columns:repeat(auto-fit,minmax(220px,1fr));gap:16px}.report-menu a{padding:20px;background:white;border:1px solid var(--border);border-radius:14px}.report-summary{display:grid;grid-template-columns:repeat(auto-fit,minmax(160px,1fr));gap:12px}.report-summary div{padding:16px;background:var(--surface);border:1px solid var(--border);border-radius:12px}.report-summary strong{display:block;font-size:24px;margin-top:8px}.operation-form-grid{align-items:end}.table-wrap{margin-top:16px}@media print{.filters,.operation-actions{display:none}.panel{break-inside:auto}}`],
 template:`<div class="page-heading"><div><p class="eyebrow">المتابعة والتحليل</p><h1>{{definition?.label || 'مركز التقارير'}}</h1><p>{{definition?.description || 'تقارير التشغيل والمالية ضمن صلاحيات حسابك. التقارير للقراءة والتصدير.'}}</p></div></div>
 @if (!definition) {<div class="report-menu">@for(r of allowed();track r.kind){<a [routerLink]="'/reports/'+r.kind" [attr.aria-label]="r.label"><strong>{{r.label}}</strong><p>{{r.description}}</p></a>}</div>}
 @else {<div class="panel filters"><nav class="operation-actions"><a routerLink="/reports">كل التقارير</a></nav>
 <form (ngSubmit)="load(1)" class="operation-form-grid">
 @if(kind!=='reconciliation'){<label>من تاريخ<input type="date" aria-label="من تاريخ" name="from" [(ngModel)]="from" [disabled]="busy()" /></label><label>إلى تاريخ<input type="date" aria-label="إلى تاريخ" name="to" [(ngModel)]="to" [disabled]="busy()" /></label>}
 @if(usesBranch()){<label>الفرع<select aria-label="الفرع" name="branch" [(ngModel)]="branch" [disabled]="busy()"><option value="">كل الفروع المسموحة</option>@for(b of branches();track b.branchId){<option [value]="b.branchId">{{b.name}}</option>}</select></label>}
 @if(usesShipment()){<label>التاجر<select aria-label="التاجر" name="merchant" [(ngModel)]="merchant" [disabled]="busy()"><option value="">كل التجار</option>@for(p of merchants();track p.id){<option [value]="p.id">{{p.code}} — {{p.name}}</option>}</select></label>
 <label>المحافظة<select aria-label="المحافظة" name="gov" [(ngModel)]="gov" (ngModelChange)="area=''" [disabled]="busy()"><option value="">كل المحافظات</option>@for(g of governors();track g.governorateId){<option [value]="g.governorateId">{{g.nameAr||g.nameEn}}</option>}</select></label>
 <label>المنطقة<select aria-label="المنطقة" name="area" [(ngModel)]="area" [disabled]="busy()"><option value="">كل المناطق</option>@for(a of filteredAreas();track a.areaId){<option [value]="a.areaId">{{a.code}} — {{a.nameAr||a.nameEn}}</option>}</select></label>}
 @if(usesHolder()){<label>نوع الجهة<select aria-label="نوع الجهة" name="holderType" [(ngModel)]="holderType" (ngModelChange)="holder=''" [disabled]="busy()"><option value="">الكل</option><option value="COURIER">مندوب</option><option value="AGENT">وكيل</option>@if(definition.group==='operations'){<option value="WAREHOUSE">مخزن</option>}@if(['settlements','payments','refunds'].includes(kind)){<option value="MERCHANT">تاجر</option>}</select></label>
 <label>الجهة<select aria-label="الجهة" name="holder" [(ngModel)]="holder" [disabled]="busy() || !holderType"><option value="">كل الجهات من النوع المختار</option>@for(p of holderOptions();track p.id){<option [value]="p.id">{{p.code || ''}} — {{p.name}}</option>}</select></label>}
 @if(kind==='statement'||['settlements','payments','refunds'].includes(kind)){<label>الحساب المالي<select aria-label="الحساب المالي" name="account" [(ngModel)]="account" [disabled]="busy()"><option value="">{{kind==='statement'?'اختر الحساب':'كل الحسابات'}}</option>@for(a of accounts();track a.id){<option [value]="a.id">{{accountName(a)}}</option>}</select></label>}
 @if(!['summary','cash','statement','reconciliation'].includes(kind)){<label>الحالة<select aria-label="الحالة" name="status" [(ngModel)]="status" [disabled]="busy()"><option value="">كل الحالات</option>@for(s of statuses();track s){<option [value]="s">{{translate(s)}}</option>}</select></label>}
 @if(kind==='returns'){<label>نوع المرتجع<select aria-label="نوع المرتجع" name="returnKind" [(ngModel)]="returnKind" [disabled]="busy()"><option value="">كل الأنواع</option><option value="PRE_DELIVERY">قبل التسليم</option><option value="POST_DELIVERY">بعد التسليم</option></select></label>}
 @if(kind==='waiting'){<label>مرحلة الانتظار<select aria-label="مرحلة الانتظار" name="stage" [(ngModel)]="stage" [disabled]="busy()"><option value="">كل المراحل</option>@for(s of stages;track s){<option [value]="s">{{translate(s)}}</option>}</select></label><label>انتظار على الأقل (ساعات)<input name="hours" aria-label="انتظار على الأقل" type="number" min="0" max="87600" step="1" [(ngModel)]="hours" [disabled]="busy()" /></label><label>التأخير<select name="overdue" aria-label="التأخير" [(ngModel)]="overdue" [disabled]="busy()"><option value="">الكل</option><option value="true">المتأخرة فقط</option><option value="false">غير المتأخرة</option></select></label>}
 <button class="button primary" [disabled]="busy()">عرض التقرير</button></form><p>الفترة حسب UTC وتشمل يوم النهاية. إذا تُركت فارغة: آخر 30 يومًا، ما عدا العهدة الحالية والانتظار يعرضان كل السجلات، والمطابقة تعرض الوضع الحالي.</p></div>
 @if(error()){<p role="alert" class="notice danger">{{error()}}</p>}
 @if(data()){<div class="panel"><div class="operation-actions"><button class="button primary" (click)="download()" [disabled]="busy()||downloading()||!canAction('EXPORT')">{{downloading()?'جارٍ التصدير…':'تصدير Excel — كل النتائج'}}</button><button class="button" (click)="print()" [disabled]="!canAction('PRINT')">طباعة الصفحة المعروضة</button><span>عدد النتائج: {{total()}} · صفحة {{page}} · استخراج {{generated() | date:'yyyy-MM-dd HH:mm':'UTC'}} UTC</span></div>
 <p>التقرير والتصدير يعتمدان الفلاتر التي تم تطبيقها عند آخر عرض ناجح للتقرير.</p><p>الفلاتر المطبقة: {{appliedDescription()}}</p>
 @if(kind==='reconciliation'){<p [class]="data()!['isConsistent']?'notice':'notice danger'">{{data()!['isConsistent']?'لم يُكتشف اختلاف في فحوص المطابقة الحالية.':'توجد اختلافات تحتاج مراجعة.'}}</p>}
 <div class="report-summary">@for(m of metrics();track m.key){<div>{{m.label}}<strong>{{m.value|number:'1.0-2'}}</strong></div>}</div>
 @for(section of sections();track section.key){<h2>{{section.label}}</h2><div class="table-wrap"><table><thead><tr><th>الفئة</th><th>العدد</th></tr></thead><tbody>@for(row of section.rows;track $index){<tr><td>{{translate(row['kind']||'')}} {{translate(row['status']||row['holderType']||row['resultCode']||'')}}</td><td>{{row['count']}}</td></tr>}</tbody></table></div>}
 @if(definition.columns.length){<div class="table-wrap"><table><thead><tr>@for(c of definition.columns;track c.key){<th>{{c.label}}</th>}</tr></thead><tbody>@for(row of items();track $index){<tr>@for(c of definition.columns;track c.key){<td>{{cell(row,c)}}</td>}</tr>}@empty{<tr><td [attr.colspan]="definition.columns.length">لا توجد نتائج تطابق الفلاتر.</td></tr>}</tbody></table></div>
 <div class="operation-actions"><button class="button" (click)="load(page-1)" [disabled]="busy()||page===1">السابق</button><button class="button" (click)="load(page+1)" [disabled]="busy()||page*25>=total()">التالي</button></div>}
 </div>}}
 `,
})
export class ReportsPage {
 auth=inject(Auth);private api=inject(Reports);private operations=inject(Operations);private destroy=inject(DestroyRef);
 kind=inject(ActivatedRoute).snapshot.data['kind'] as string || '';definition=reportPages.find(r=>r.kind===this.kind);
 busy=signal(false);downloading=signal(false);error=signal('');data=signal<Record<string,any>|null>(null);
 branches=signal<Branch[]>([]);merchants=signal<any[]>([]);couriers=signal<any[]>([]);agents=signal<any[]>([]);warehouses=signal<any[]>([]);accounts=signal<any[]>([]);governors=signal<any[]>([]);areas=signal<any[]>([]);
 from='';to='';branch='';merchant='';gov='';area='';holderType='';holder='';account='';status='';returnKind='';stage='';hours:number|null=null;overdue='';page=1;
 private applied:Record<string,string>={};private appliedAccount='';private captured='';stages=Object.keys(stageNames);
 constructor(){
  if(!this.definition)return;
  const load=<T>(permission:string,path:string,target:{set:(value:T[])=>void})=>{if(this.auth.has(permission))this.operations.all<T>(path).pipe(takeUntilDestroyed(this.destroy)).subscribe({next:x=>target.set(x),error:()=>this.error.set('تعذر تحميل بعض اختيارات الفلاتر؛ تحقق من الصلاحيات والاتصال.')});};
  load('CORE_BRANCHES_READ','/api/v1/core/branches',this.branches);load('PARTY_MERCHANTS_READ','/api/v1/parties/merchants',this.merchants);load('PARTY_COURIERS_READ','/api/v1/parties/couriers',this.couriers);load('PARTY_AGENTS_READ','/api/v1/parties/agents',this.agents);load('CORE_WAREHOUSES_READ','/api/v1/core/warehouses',this.warehouses);
  if(this.auth.user()?.branchAccess?.allBranches)load('FIN_ACCOUNTS_READ','/api/v1/finance/accounts',this.accounts);
  load('CORE_GEOGRAPHY_READ','/api/v1/core/governorates',this.governors);load('CORE_GEOGRAPHY_READ','/api/v1/core/areas',this.areas);
  if(this.kind!=='statement')this.load(1);
 }
 allowed(){return reportPages.filter(r=>canReadReport(this.auth,r));}
 canLeave(){return !this.busy()&&!this.downloading();}
 usesShipment(){return this.definition?.group==='operations'||['collections','shipping-fees','shipping-charges','refunds'].includes(this.kind||'');}
 usesBranch(){return this.usesShipment()||this.kind==='cash-handovers';}
 usesHolder(){return this.definition?.group!=='finance';}
 filteredAreas(){return this.areas().filter(a=>!this.gov||String(a.governorateId)===this.gov);}
 holderOptions(){return this.holderType==='COURIER'?this.couriers():this.holderType==='AGENT'?this.agents():this.holderType==='MERCHANT'?this.merchants():this.warehouses().map(w=>({id:w.warehouseId,name:w.name}));}
 accountName(a:any){const type=a.partyType;const list=type==='MERCHANT'?this.merchants():type==='COURIER'?this.couriers():this.agents();const id=a.merchantId||a.courierId||a.agentId;return this.translate(type)+' — '+(list.find(p=>p.id===id)?.name||id||'')+' · حساب '+a.id;}
 statuses(){return this.kind==='collections'?['CONFIRMED','REVERSED','CANCELLED']:this.kind==='shipping-fees'?['COLLECTED']:this.kind==='cash-handovers'?['DRAFT','SUBMITTED','CONFIRMED']:this.kind==='settlements'?['DRAFT','APPROVED','PAID','CANCELLED']:this.kind==='payments'?['DRAFT','CONFIRMED','REVERSED','CANCELLED']:this.kind==='refunds'?['REFUNDED']:this.kind==='returns'?['REQUESTED','APPROVED','REJECTED','IN_PROGRESS','PICKUP_ASSIGNED','PICKED_UP','AT_WAREHOUSE','COMPLETED','CANCELLED']:Object.keys(statusNames);}
 translate(code:string){return statusNames[code]||stageNames[code]||({COURIER:'مندوب',AGENT:'وكيل',WAREHOUSE:'مخزن',MERCHANT:'تاجر',PRE_DELIVERY:'قبل التسليم',POST_DELIVERY:'بعد التسليم',DRAFT:'مسودة',SUBMITTED:'مقدمة',CONFIRMED:'مؤكدة',APPROVED:'معتمدة',PAID:'مدفوعة',REVERSED:'معكوسة',POSTED:'مسجلة',COLLECTED:'محصلة',REFUNDED:'تم الرد',CASH:'نقدي',BANK_TRANSFER:'تحويل بنكي'} as Record<string,string>)[code]||code;}
 filters(){const params:Record<string,string>={};const set=(key:string,value:string)=>{if(value)params[key]=value;};
  if(this.kind!=='reconciliation'){set('from',this.from);set('to',this.to);}
  if(this.usesBranch())set('branchId',this.branch);
  if(this.usesShipment()){set('merchantId',this.merchant);set('governorateId',this.gov);set('areaId',this.area);}
  if(this.usesHolder()){set('holderType',this.holderType);set('holderId',this.holder);}
  if(this.definition?.group==='details'&&['settlements','payments','refunds'].includes(this.kind||''))set('accountId',this.account);
  if(!['summary','cash','statement','reconciliation'].includes(this.kind||''))set('status',this.status);
  if(this.kind==='returns')set('returnKind',this.returnKind);
  if(this.kind==='waiting'){set('waitingStage',this.stage);set('overdueOnly',this.overdue);if(this.hours!==null)params['minWaitingHours']=String(this.hours);}
  return params;
 }
 async load(page:number){if(this.busy()||!this.definition)return;this.error.set('');let params=page===1?this.filters():this.applied;let account=page===1?this.account:this.appliedAccount;
  if(this.kind==='statement'&&!account){this.error.set('اختر الحساب المالي لعرض كشفه.');return;}
  if(params['from']&&params['to']&&params['from']>params['to']){this.error.set('بداية الفترة يجب أن تسبق نهايتها.');return;}
  this.busy.set(true);
  try{const result=await firstValueFrom(this.api.get(this.definition,account,{...params,...(!['summary','cash'].includes(this.kind||'')?{page:String(page),pageSize:'25'}:{})}));this.data.set(result);this.applied={...params};this.appliedAccount=account;this.page=page;this.captured=new Date().toISOString();}
  catch(e){this.error.set(reportError(e));}finally{this.busy.set(false);}
 }
 items():Record<string,any>[]{return this.data()?.['items']||[];}
 total(){return this.data()?.['totalCount']??this.items().length;}
 generated(){return this.data()?.['generatedAtUtc']||this.data()?.['generatedAt']||this.data()?.['checkedAt']||this.captured;}
 appliedDescription(){const names:Record<string,string>={from:'من',to:'إلى',branchId:'الفرع',merchantId:'التاجر',governorateId:'المحافظة',areaId:'المنطقة',holderType:'نوع الجهة',holderId:'الجهة',accountId:'الحساب',status:'الحالة',waitingStage:'مرحلة الانتظار',minWaitingHours:'حد الانتظار بالساعات',overdueOnly:'المتأخرة فقط',returnKind:'نوع المرتجع'};return Object.entries({...this.applied,...(this.appliedAccount?{accountId:this.appliedAccount}:{})}).map(([key,value])=>(names[key]||key)+': '+this.translate(value)).join(' · ')||'النطاق المسموح والفترة الافتراضية';}
 metrics(){const data=this.data()||{};const metrics=Object.entries(data).filter(([key,value])=>typeof value==='number'&&!!reportLabels[key]).map(([key,value])=>({key,label:reportLabels[key],value:value as number}));if(this.definition?.amounts)this.definition.amounts.forEach((label,i)=>metrics.push({key:'total'+i,label:'إجمالي '+label,value:data[['totalAmount','totalSecondAmount','totalThirdAmount'][i]]||0}));return metrics;}
 sections(){return Object.entries(this.data()||{}).filter(([key,value])=>Array.isArray(value)&&key!=='items'&&!!reportLabels[key]).map(([key,value])=>({key,label:reportLabels[key],rows:value as Record<string,any>[]}));}
 cell(row:Record<string,any>,c:ReportColumn){const value=row[c.key];if(value===null||value===undefined)return '—';if(c.type==='money')return Number(value).toLocaleString('en-US',{minimumFractionDigits:2,maximumFractionDigits:2});if(c.type==='date'){const date=new Date(/(?:Z|[+-]\d{2}:\d{2})$/.test(String(value))?value:value+'Z');return Number.isFinite(date.getTime())?date.toISOString().replace('T',' ').slice(0,19):'—';}if(c.type==='bool')return value?'نعم':'لا';if(c.type==='duration')return (Number(value)/3600).toFixed(1)+' ساعة';if(c.type==='code')return this.translate(String(value));const lists:Record<string,any[]>={branchId:this.branches(),merchantId:this.merchants(),governorateId:this.governors(),areaId:this.areas()};if(lists[c.key]){const name=lists[c.key].find(x=>String(x[c.key]??x.id)===String(value));if(name)return (name.name||name.nameAr||name.nameEn)+' · '+value;}return String(value);}
 canAction(action:string){return this.auth.has(reportAction(this.kind,action));}
 async download(){if(!this.canAction('EXPORT')||!this.definition||!this.data()||this.downloading()||this.busy())return;this.downloading.set(true);this.error.set('');try{const blob=await firstValueFrom(this.api.export(this.definition,this.appliedAccount,this.applied));const url=URL.createObjectURL(blob),a=document.createElement('a');a.href=url;a.download='report-'+this.kind+'.xlsx';a.click();setTimeout(()=>URL.revokeObjectURL(url),1000);}catch(e){this.error.set(reportError(e));}finally{this.downloading.set(false);}}
 print(){if(!this.canAction('PRINT'))return;window.print();}
}



