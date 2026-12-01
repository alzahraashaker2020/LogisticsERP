import { Component, inject, signal, DestroyRef } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpClient, HttpParams } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { forkJoin, of } from 'rxjs';
import { Auth, errorMessage } from '../core/auth';
import {
  Branch,
  Page,
  Shipment,
  Summary,
  Waiting,
  statusLabel,
  statusTone,
  stageNames,
} from '../core/models';
import { Icon } from '../shared/icon';
@Component({
  imports: [DatePipe, DecimalPipe, FormsModule, RouterLink, Icon],
  template: `
    <div class="page-heading">
      <div>
        <span class="eyebrow">نظرة على التشغيل</span>
        <h1>كل حركة، في مكانها.</h1>
        <p class="muted">متابعة الشحنات والعهدة وما يحتاج انتباهك.</p>
      </div>
      <button class="button secondary" (click)="load()" [disabled]="loading()">
        <app-icon name="refresh" /> تحديث البيانات
      </button>
    </div>
    <section class="overview-banner">
      <div>
        <span class="banner-tag"><span class="live-dot"></span> بيانات مباشرة من النظام</span>
        <h2>
          أهلًا، <bdi>{{ auth.user()?.username }}</bdi>
        </h2>
        <p>تابع دورة التشغيل واتخذ الخطوة التالية من بيانات واضحة.</p>
      </div>
      <div class="banner-graphic" aria-hidden="true"><app-icon name="truck" /></div>
    </section>
    <div class="filter-strip">
      <span
        ><app-icon name="pin" />{{
          auth.user()?.branchAccess?.allBranches ? 'كل فروع شركتك' : 'بيانات فرعك فقط'
        }}</span
      ><label
        >الفترة
        <select [(ngModel)]="period" (ngModelChange)="load()">
          <option value="today">اليوم</option>
          <option value="week">آخر ٧ أيام</option>
          <option value="month">آخر ٣٠ يومًا</option>
        </select></label
      >
      @if (branches().length > 1) {
        <label
          >الفرع
          <select [(ngModel)]="branch" (ngModelChange)="load()">
            <option value="">كل الفروع المسموحة</option>
            @for (b of branches(); track b.branchId) {
              <option [value]="b.branchId">{{ b.name }}</option>
            }
          </select></label
        >
      }
      <span class="updated">
        @if (updated()) {
          آخر تحديث {{ updated() | date: 'HH:mm' }}
        }
      </span>
    </div>
    @if (error()) {
      <div class="notice danger" role="alert">
        {{ error() }} <button class="text-button" (click)="load()">إعادة المحاولة</button>
      </div>
    }
    @if (!auth.has('OPS_REPORTS_READ')) {
      <div class="empty-state">
        <app-icon name="shield" />
        <h2>لوحة التقارير غير متاحة لحسابك</h2>
        <p>استخدم الإجراءات المسموحة من القائمة، أو اطلب صلاحية التقارير من مسؤول النظام.</p>
      </div>
    } @else if (loading()) {
      <div class="loading-block" role="status">
        <span class="spinner"></span> جارٍ تحميل بيانات التشغيل…
      </div>
    } @else if (summary(); as s) {
      <section class="metrics">
        <article class="metric">
          <span class="metric-icon info"><app-icon name="box" /></span>
          <p>الشحنات المنشأة</p>
          <strong>{{ s.shipmentsCreated | number }}</strong
          ><small>خلال الفترة المحددة</small>
        </article>
        <article class="metric">
          <span class="metric-icon success"><app-icon name="check" /></span>
          <p>تم تسليمها</p>
          <strong>{{ delivered() | number }}</strong
          ><small>حالة الشحنات المنشأة في الفترة</small>
        </article>
        <article class="metric">
          <span class="metric-icon info"><app-icon name="truck" /></span>
          <p>العهدة الحالية</p>
          <strong>{{ s.currentCustodyCount | number }}</strong
          ><small>كل العهد المفتوحة ضمن النطاق</small>
        </article>
        <article class="metric">
          <span class="metric-icon warning"><app-icon name="clock" /></span>
          <p>تحتاج متابعة</p>
          <strong>{{ overdue()?.totalCount | number }}</strong
          ><small>توصيل متأخر أو موعد إعادة توصيل فات</small>
        </article>
      </section>
      <div class="dashboard-grid">
        <section class="panel">
          <div class="panel-heading">
            <div>
              <h2>حالات الشحنات</h2>
              <p>توزيع الشحنات المنشأة في الفترة</p>
            </div>
            <app-icon name="chart" />
          </div>
          @if (!s.shipmentsByCurrentStatus.length) {
            <div class="empty-state compact">
              <app-icon name="box" />
              <p>لا توجد شحنات منشأة في الفترة المحددة.</p>
            </div>
          } @else {
            <div class="status-bars">
              @for (item of s.shipmentsByCurrentStatus; track item.status) {
                <div>
                  <div class="bar-label">
                    <span>{{ label(item.status) }}</span
                    ><strong>{{ item.count | number }}</strong>
                  </div>
                  <div class="bar-track">
                    <span
                      [class]="tone(item.status)"
                      [style.width.%]="
                        s.shipmentsCreated ? (item.count / s.shipmentsCreated) * 100 : 0
                      "
                    ></span>
                  </div>
                </div>
              }
            </div>
          }
          <div class="panel-bottom">
            <span>محاولات التوصيل</span><strong>{{ s.deliveryAttemptCount | number }}</strong
            ><span>طلبات المرتجع</span><strong>{{ s.returnRequestCount | number }}</strong>
          </div>
        </section>
        <section class="panel">
          <div class="panel-heading">
            <div>
              <h2>تحتاج انتباهك</h2>
              <p>بعد ٢٤ ساعة من الخروج أو فوات موعد إعادة التوصيل</p>
            </div>
            <span class="badge warning">{{ overdue()?.totalCount | number }}</span>
          </div>
          @if (!overdue()?.items?.length) {
            <div class="empty-state compact">
              <span class="empty-icon success"><app-icon name="check" /></span>
              <h3>لا توجد شحنات متأخرة حاليًا</h3>
              <p>المتابعة محدثة ضمن نطاق حسابك.</p>
            </div>
          } @else {
            <div class="attention-list">
              @for (item of overdue()?.items; track item.id) {
                <div>
                  <span class="metric-icon warning"><app-icon name="clock" /></span>
                  <div>
                    @if (auth.has('OPS_SHIPMENTS_READ')) {
                      <a [routerLink]="['/shipments', item.id]"
                        ><bdi>{{ item.trackingNo }}</bdi></a
                      >
                    } @else {
                      <bdi>{{ item.trackingNo }}</bdi>
                    }
                    <small>{{ stages[item.stage] ?? 'متابعة الشحنة' }}</small>
                  </div>
                  <span class="badge warning">متأخرة</span>
                </div>
              }
            </div>
          }
        </section>
      </div>
      @if (auth.has('OPS_SHIPMENTS_READ')) {
        <section class="panel shipment-panel">
          <div class="panel-heading">
            <div>
              <h2>آخر الشحنات</h2>
              <p>أحدث الشحنات · كل الفترات والفروع المسموحة</p>
            </div>
            <a class="text-link" routerLink="/shipments">عرض الشحنات <app-icon name="arrow" /></a>
          </div>
          <div class="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>رقم الشحنة</th>
                  <th>العميل</th>
                  <th>الحالة</th>
                  <th>قيمة الطلب</th>
                  <th>تاريخ الإنشاء</th>
                </tr>
              </thead>
              <tbody>
                @for (ship of latest()?.items; track ship.id) {
                  <tr>
                    <td>
                      <a class="tracking" [routerLink]="['/shipments', ship.id]">{{
                        ship.trackingNo
                      }}</a>
                    </td>
                    <td>{{ ship.customerName }}</td>
                    <td>
                      <span [class]="'badge ' + tone(ship.status)">{{ label(ship.status) }}</span>
                    </td>
                    <td>{{ ship.orderAmount | number }} <small>ج.م</small></td>
                    <td>{{ ship.createdAt | date: 'dd/MM/yyyy' }}</td>
                  </tr>
                } @empty {
                  <tr>
                    <td colspan="5" class="table-empty">لا توجد شحنات لعرضها.</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </section>
      }
    }
  `,
})
export class Dashboard {
  auth = inject(Auth);
  private http = inject(HttpClient);
  private destroy = inject(DestroyRef);
  loading = signal(false);
  error = signal('');
  summary = signal<Summary | null>(null);
  overdue = signal<Page<Waiting> | null>(null);
  latest = signal<Page<Shipment> | null>(null);
  branches = signal<Branch[]>([]);
  updated = signal<Date | null>(null);
  period = 'month';
  branch = '';
  label = statusLabel;
  tone = statusTone;
  stages = stageNames;
  private generation = 0;
  constructor() {
    if (this.auth.has('CORE_BRANCHES_READ'))
      this.http
        .get<Page<Branch>>('/api/v1/core/branches?pageSize=100')
        .pipe(takeUntilDestroyed(this.destroy))
        .subscribe({ next: (p) => this.branches.set(p.items), error: () => {} });
    this.load();
  }
  delivered() {
    return (
      this.summary()?.shipmentsByCurrentStatus.find((x) => x.status === 'DELIVERED')?.count ?? 0
    );
  }
  load() {
    if (!this.auth.has('OPS_REPORTS_READ')) return;
    const generation = ++this.generation;
    this.loading.set(true);
    this.error.set('');
    const now = new Date(),
      start = new Date(now);
    start.setUTCDate(
      start.getUTCDate() - (this.period === 'today' ? 0 : this.period === 'week' ? 6 : 29),
    );
    let p = new HttpParams()
      .set('from', start.toISOString().slice(0, 10))
      .set('to', now.toISOString().slice(0, 10));
    if (this.branch) p = p.set('branchId', this.branch);
    let waiting = new HttpParams().set('overdueOnly', 'true').set('pageSize', 5);
    if (this.branch) waiting = waiting.set('branchId', this.branch);
    forkJoin({
      summary: this.http.get<Summary>('/api/v1/reports/operations/summary', { params: p }),
      waiting: this.http.get<Page<Waiting>>('/api/v1/reports/operations/waiting', {
        params: waiting,
      }),
      latest: this.auth.has('OPS_SHIPMENTS_READ')
        ? this.http.get<Page<Shipment>>('/api/v1/shipments?pageSize=5')
        : of(null),
    })
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: (r) => {
          if (generation !== this.generation) return;
          this.summary.set(r.summary);
          this.overdue.set(r.waiting);
          this.latest.set(r.latest);
          this.updated.set(new Date());
          this.loading.set(false);
        },
        error: (e) => {
          if (generation !== this.generation) return;
          this.loading.set(false);
          this.error.set(errorMessage(e));
        },
      });
  }
}
