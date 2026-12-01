import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter, finalize } from 'rxjs';
import { Auth, errorMessage } from '../core/auth';
import { Icon } from '../shared/icon';
import { deliveryPermissions } from '../core/delivery';
import { cashPermissions, handoverPermissions } from '../core/cash';
import { returnPermissions } from '../core/returns';
import { financePermissions } from '../core/finance';
import { masterPages } from '../core/master-data';
import { pricingPages } from '../core/pricing';
import { reportPages, canReadReport } from '../core/reports';
import { administrationPages, canAdminister } from '../core/user-administration';
@Component({
  styles: [
    `
      .sidebar {
        overflow-y: auto;
      }
      .section-toggle { width:100%; display:flex; align-items:center; justify-content:space-between; gap:12px; margin:10px 0 6px; padding:13px 14px; border:1px solid #ffffff18; border-radius:9px; background:#ffffff06; color:#c6d7e6; font:inherit; font-size:13px; text-align:right; cursor:pointer; }
      .section-toggle:hover, .section-toggle.section-active { background:#ffffff12; color:white; }
      .section-toggle:focus-visible { outline:2px solid #73d5eb; outline-offset:2px; }
      .chevron { display:inline-block; transition:transform .15s; }
      .section-toggle[aria-expanded=true] .chevron { transform:rotate(180deg); }
      .group-links { margin-inline-start:10px; padding-inline-start:6px; border-inline-start:1px solid #ffffff20; }
    `,
  ],
  imports: [RouterLink, RouterLinkActive, RouterOutlet, FormsModule, Icon],
  template: ` <a class="skip-link" href="#main">انتقل للمحتوى</a>
    <div class="app-layout" [class.nav-open]="open()">
      <aside class="sidebar" aria-label="القائمة الرئيسية">
        <a routerLink="/" class="brand"
          ><span class="brand-mark"><app-icon name="box" /></span
          ><span><strong>لوجستكس</strong><small>LOGISTICS ERP</small></span></a
        >
        <div class="workspace-label"><span class="live-dot"></span> مساحة التشغيل</div>
        <p class="nav-label">الرئيسية</p>
        <nav>
          @if(auth.user()?.partyAccess){<a routerLink="/my-shipments" routerLinkActive="active" (click)="open.set(false)">شحناتي وتتبع التوصيل</a>@if(auth.has("OPS_SHIPMENTS_READ")&&(auth.has("OPS_PRINT_QR")||auth.has("OPS_PRINT_WAYBILL"))){<a routerLink="/shipment-print" routerLinkActive="active" (click)="open.set(false)">طباعة QR والبوليصة</a>}}@else{
          @if(auth.has("OPS_SHIPMENTS_READ")&&(auth.has("OPS_PRINT_QR")||auth.has("OPS_PRINT_WAYBILL"))){<a routerLink="/shipment-print" routerLinkActive="active" (click)="open.set(false)">طباعة QR والبوليصة</a>}
          @if(auth.has('OPS_COURIER_LOCATIONS_READ')){<a routerLink="/courier-locations" routerLinkActive="active" (click)="open.set(false)">مواقع المناديب</a>}
          <a routerLink="/" routerLinkActive="active" [routerLinkActiveOptions]="{exact:true}" (click)="open.set(false)"><app-icon name="dashboard" />لوحة التشغيل</a>
          @if(auth.has('OPS_SHIPMENTS_READ')){<a routerLink="/shipments" routerLinkActive="active" [routerLinkActiveOptions]="{exact:true}" (click)="open.set(false)"><app-icon name="box" />الشحنات</a>}
          @if(canShipping()){
            <button class="section-toggle" type="button" (click)="toggleGroup('shipping')" [attr.aria-expanded]="groupOpen('shipping')" aria-controls="nav-shipping" [class.section-active]="activeGroup()==='shipping'">عمليات الشحن<span class="chevron" aria-hidden="true">⌄</span></button>
            <div id="nav-shipping" class="group-links" [hidden]="!groupOpen('shipping')">
              @if(auth.has('OPS_SHIPMENTS_CREATE')){<a routerLink="/shipments/new" routerLinkActive="active" (click)="open.set(false)"><app-icon name="box" />إنشاء شحنة</a>}
              @if(auth.has('OPS_SHIPMENTS_RECEIVE')){<a routerLink="/receiving" routerLinkActive="active" (click)="open.set(false)"><app-icon name="truck" />استلام الشحنات</a>}
              @if(auth.has('OPS_SORTING_CREATE')){<a routerLink="/sorting" routerLinkActive="active" (click)="open.set(false)"><app-icon name="check" />فرز الشحنات</a>}
              @if(auth.has('OPS_SHIPMENTS_READ')&&auth.has('OPS_ASSIGNMENTS_CREATE')){<a routerLink="/bulk-assignments" routerLinkActive="active" (click)="open.set(false)"><app-icon name="truck" />إسناد الشحنات</a>}
              @if(canDeliver()){<a routerLink="/delivery" routerLinkActive="active" (click)="open.set(false)"><app-icon name="truck" />توصيل الشحنات</a>}
              @if(canReturns()){<a routerLink="/returns" routerLinkActive="active" (click)="open.set(false)"><app-icon name="box" />المرتجعات</a>}
            </div>
          }
          @if(canFinancialOperations()){
            <button class="section-toggle" type="button" (click)="toggleGroup('finance')" [attr.aria-expanded]="groupOpen('finance')" aria-controls="nav-finance" [class.section-active]="activeGroup()==='finance'">العمليات المالية<span class="chevron" aria-hidden="true">⌄</span></button>
            <div id="nav-finance" class="group-links" [hidden]="!groupOpen('finance')">
              @if(canCollect()){<a routerLink="/collections" routerLinkActive="active" (click)="open.set(false)"><app-icon name="check" />تحصيل الشحنات</a>}
              @if(canHandover()){<a routerLink="/cash-handovers" routerLinkActive="active" (click)="open.set(false)"><app-icon name="box" />العهدة النقدية</a>}
              @if(canFinance()){<a routerLink="/settlements" routerLinkActive="active" (click)="open.set(false)"><app-icon name="check" />التسويات</a><a routerLink="/payments" routerLinkActive="active" (click)="open.set(false)"><app-icon name="check" />المدفوعات</a>}
            </div>
          }
          @if(canSeeMasterData()){
            <button class="section-toggle" type="button" (click)="toggleGroup('masters')" [attr.aria-expanded]="groupOpen('masters')" aria-controls="nav-masters" [class.section-active]="activeGroup()==='masters'">البيانات الأساسية<span class="chevron" aria-hidden="true">⌄</span></button>
            <div id="nav-masters" class="group-links" [hidden]="!groupOpen('masters')">
              @for(item of masters;track item.kind){@if(canOpenMaster(item.kind,item.permission)){<a [routerLink]="'/master-data/'+item.kind" routerLinkActive="active" (click)="open.set(false)"><app-icon name="box" />{{item.label}}</a>}}
              @if(auth.has('CORE_GEOGRAPHY_READ')){<a routerLink="/governorates" routerLinkActive="active" (click)="open.set(false)"><app-icon name="pin" />المحافظات</a><a routerLink="/areas" routerLinkActive="active" (click)="open.set(false)"><app-icon name="pin" />المناطق</a>}
              @for(item of pricing;track item.kind){@if(auth.user()?.branchAccess?.allBranches&&auth.has('CORE_GEOGRAPHY_READ')&&auth.has('PRICE_'+item.code+'_READ')&&(item.kind==='couriers'||auth.has('PARTY_'+item.code+'_READ'))){<a [routerLink]="'/pricing/'+item.kind" routerLinkActive="active" (click)="open.set(false)"><app-icon name="pin" />{{item.label}}</a>}}
            </div>
          }
          @if(canReports()){
            <button class="section-toggle" type="button" (click)="toggleGroup('reports')" [attr.aria-expanded]="groupOpen('reports')" aria-controls="nav-reports" [class.section-active]="activeGroup()==='reports'">التقارير<span class="chevron" aria-hidden="true">⌄</span></button>
            <div id="nav-reports" class="group-links" [hidden]="!groupOpen('reports')"><a routerLink="/reports" routerLinkActive="active" (click)="open.set(false)"><app-icon name="dashboard" />مركز التقارير</a></div>
          }
          @if(canSettings()){
            <button class="section-toggle" type="button" (click)="toggleGroup('settings')" [attr.aria-expanded]="groupOpen('settings')" aria-controls="nav-settings" [class.section-active]="activeGroup()==='settings'">الإعدادات<span class="chevron" aria-hidden="true">⌄</span></button>
            <div id="nav-settings" class="group-links" [hidden]="!groupOpen('settings')">@if(auth.has('COMPANY_BRANDING_READ')){<a routerLink="/settings/company-branding" routerLinkActive="active" (click)="open.set(false)">هوية الشركة والطباعة</a>}@for(item of administration;track item.kind){@if(canAdministration(item.kind)){<a [routerLink]="'/settings/'+item.kind" routerLinkActive="active" (click)="open.set(false)"><app-icon name="user" />{{item.label}}</a>}}</div>
          }
          }<p class="nav-label">الملف الشخصي</p>
          <a routerLink="/profile" routerLinkActive="active" (click)="open.set(false)"><app-icon name="user" />ملفي الشخصي</a>
        </nav>
        <div class="sidebar-note">
          <app-icon name="pin" /><strong>{{
            auth.user()?.partyAccess ? 'شحنات حسابك' : auth.user()?.branchAccess?.allBranches ? 'كل فروع الشركة' : 'نطاق الفرع'
          }}</strong
          ><small>{{
            auth.user()?.partyAccess ? 'الشحنات الخاصة بالطرف المرتبط بحسابك' : auth.user()?.branchAccess?.allBranches
              ? 'الإجراءات حسب صلاحيات حسابك'
              : auth.user()?.branchAccess?.branchId
                ? 'فرع رقم ' + auth.user()?.branchAccess?.branchId
                : 'لا يوجد فرع مخصص'
          }}</small>
        </div>
        <div class="sidebar-footer">
          خطوة بخطوة. من الباب للباب.<br /><span>واجهة التشغيل · الشحنات والمخزن</span>
        </div>
      </aside>
      @if (open()) {
        <button class="nav-backdrop" aria-label="إغلاق القائمة" (click)="open.set(false)"></button>
      }
      <div class="workspace">
        <header class="topbar">
          <button
            class="icon-button mobile-menu"
            (click)="open.set(!open())"
            aria-label="القائمة الرئيسية"
            [attr.aria-expanded]="open()"
          >
            <app-icon name="menu" />
          </button>
          <div class="topbar-title">
            مساحة العمل <span>/ الشركة {{ auth.user()?.companyId }}</span>
          </div>
          @if (auth.has('OPS_SHIPMENTS_READ')&&!auth.user()?.partyAccess) {
            <form class="header-search" (ngSubmit)="search()">
              <app-icon name="search" /><input
                [(ngModel)]="query"
                name="search"
                aria-label="البحث عن شحنة"
                placeholder="رقم الشحنة، اسم العميل أو الهاتف…"
                maxlength="200"
              />
            </form>
          }
          <a routerLink="/profile" class="user-chip"
            ><span class="avatar">{{ auth.user()?.username?.slice(0, 1)?.toUpperCase() }}</span
            ><span dir="ltr">{{ auth.user()?.username }}</span></a
          ><button
            class="icon-button logout"
            title="تسجيل الخروج"
            aria-label="تسجيل الخروج"
            [disabled]="busy()"
            (click)="logout()"
          >
            <app-icon name="logout" />
          </button>
        </header>
        <main id="main" class="main-content">
          @if (error()) {
            <p class="notice danger" role="alert">{{ error() }}</p>
          }
          <router-outlet />
        </main>
        <footer class="page-footer">
          <span>لوجستكس · كل تفاصيل التشغيل في مكان واحد</span
          ><span>النطاق والصلاحيات من حسابك</span>
        </footer>
      </div>
    </div>`,
})
export class Shell {
  private destroy=inject(DestroyRef);
  expandedGroups=signal<Set<string>>(new Set());
  activeGroup=signal<string|null>(null);
  groupOpen(group:string){return this.expandedGroups().has(group);}
  toggleGroup(group:string){this.expandedGroups.update(previous=>{const next=new Set(previous);next.has(group)?next.delete(group):next.add(group);return next;});}
  canShipping(){return this.auth.has('OPS_SHIPMENTS_CREATE')||this.auth.has('OPS_SHIPMENTS_RECEIVE')||this.auth.has('OPS_SORTING_CREATE')||this.canDeliver()||this.canReturns();}
  canFinancialOperations(){return this.canCollect()||this.canHandover()||this.canFinance();}
  canSettings(){return this.auth.has('COMPANY_BRANDING_READ')||this.administration.some(item=>this.canAdministration(item.kind));}
  private followRoute(url:string){const path=url.split(/[?#]/)[0];const group=path==='/shipments/new'||['/receiving','/sorting','/bulk-assignments','/delivery','/returns'].some(p=>path===p||path.startsWith(p+'/'))?'shipping':['/collections','/cash-handovers','/settlements','/payments','/bulk-collections'].some(p=>path===p||path.startsWith(p+'/'))?'finance':['/master-data/','/pricing/'].some(p=>path.startsWith(p))||['/governorates','/areas'].includes(path)?'masters':path.startsWith('/reports')?'reports':path.startsWith('/settings/')?'settings':null;this.activeGroup.set(group);if(group)this.expandedGroups.update(previous=>new Set([...previous,group]));}
  administration=administrationPages;
  canAdministration(kind:string){return canAdminister(this.auth,kind);}
  canReports(){return reportPages.some(r=>canReadReport(this.auth,r));}
  pricing = pricingPages;
  readonly masters = masterPages;
  canOpenMaster(kind: string, permission: string) {
    return (
      this.auth.has(permission) &&
      (this.auth.user()?.branchAccess?.allBranches || kind === 'warehouses') &&
      (kind === 'branches' || this.auth.has('CORE_BRANCHES_READ')) &&
      (!['couriers', 'agents'].includes(kind) || this.auth.has('CORE_GEOGRAPHY_READ'))
    );
  }
  canSeeMasterData() {
    return (
      this.auth.has('CORE_GEOGRAPHY_READ') ||
      this.masters.some((x) => this.canOpenMaster(x.kind, x.permission))
    );
  }
  canFinance() {
    return financePermissions.some((p) => this.auth.has(p));
  }
  canReturns() {
    return this.auth.has('OPS_SHIPMENTS_READ') && returnPermissions.some((p) => this.auth.has(p));
  }
  auth = inject(Auth);
  canCollect() {
    return this.auth.has('OPS_SHIPMENTS_READ') && cashPermissions.some((p) => this.auth.has(p));
  }
  canHandover() {
    return handoverPermissions.some((p) => this.auth.has(p));
  }
  canDeliver() {
    return this.auth.has('OPS_SHIPMENTS_READ') && deliveryPermissions.some((p) => this.auth.has(p));
  }
  router = inject(Router);
  open = signal(false);
  busy = signal(false);
  error = signal('');
  query = '';
  constructor(){this.followRoute(this.router.url);this.router.events.pipe(filter(event=>event instanceof NavigationEnd),takeUntilDestroyed(this.destroy)).subscribe(event=>this.followRoute((event as NavigationEnd).urlAfterRedirects));}
  search() {
    void this.router.navigate(['/shipments'], {
      queryParams: { search: this.query.trim() || null },
    });
  }
  logout() {
    if (this.busy()) return;
    this.error.set('');
    this.busy.set(true);
    this.auth
      .logout()
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe({ error: (e) => this.error.set(errorMessage(e)) });
  }
}


