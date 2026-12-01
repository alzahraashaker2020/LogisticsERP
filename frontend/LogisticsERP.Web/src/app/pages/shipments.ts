import { QrScanner } from '../shared/qr-scanner';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpClient, HttpParams } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { errorMessage } from '../core/auth';
import { Page, Shipment, statusLabel, statusNames, statusTone } from '../core/models';
import { Icon } from '../shared/icon';
@Component({
  imports: [QrScanner, DatePipe, DecimalPipe, FormsModule, RouterLink, Icon],
  template: ` <div class="page-heading">
      <div>
        <span class="eyebrow">متابعة الرحلة</span>
        <h1>الشحنات</h1>
        <p class="muted">ابحث وتابع كل شحنة من مكان واحد.</p>
      </div>
      <button class="button secondary" (click)="load()" [disabled]="loading()">
        <app-icon name="refresh" />تحديث
      </button>
    </div>
<app-qr-scanner [disabled]="loading()" (scanned)="search=$event;apply()"/><a class="button secondary" routerLink="/shipment-print">طباعة QR والبوليصة لشحنة أو أكثر</a>    <section class="panel">
      <form class="list-filters" (ngSubmit)="apply()">
        <div class="search-field">
          <app-icon name="search" /><input
            [(ngModel)]="search"
            name="search"
            aria-label="بحث الشحنات"
            placeholder="رقم التتبع، اسم العميل أو الهاتف"
            maxlength="200"
          />
        </div>
        <select name="status" [(ngModel)]="status" aria-label="حالة الشحنة">
          <option value="">كل الحالات</option>
          @for (entry of statuses; track entry[0]) {
            <option [value]="entry[0]">{{ entry[1] }}</option>
          }</select
        ><button class="button primary" type="submit">بحث</button
        ><button class="button secondary" type="button" (click)="reset()">مسح الفلاتر</button>
      </form>
      @if (error()) {
        <p class="notice danger" role="alert">{{ error() }}</p>
      }
      @if (loading()) {
        <div class="loading-block" role="status">
          <span class="spinner"></span>جارٍ تحميل الشحنات…
        </div>
      } @else if (result(); as data) {
        <div class="table-wrap">
          <table>
            <thead>
              <tr>
                <th>رقم الشحنة</th>
                <th>العميل</th>
                <th>الهاتف</th>
                <th>الحالة</th>
                <th>قيمة الطلب</th>
                <th>تاريخ الإنشاء</th>
                <th>التفاصيل</th>
              </tr>
            </thead>
            <tbody>
              @for (ship of data.items; track ship.id) {
                <tr>
                  <td>
                    <a class="tracking" [routerLink]="['/shipments', ship.id]">{{
                      ship.trackingNo
                    }}</a>
                  </td>
                  <td>{{ ship.customerName }}</td>
                  <td>
                    <bdi>{{ ship.customerMobile }}</bdi>
                  </td>
                  <td>
                    <span [class]="'badge ' + tone(ship.status)">{{ label(ship.status) }}</span>
                  </td>
                  <td>{{ ship.orderAmount | number }} <small>ج.م</small></td>
                  <td>{{ ship.createdAt | date: 'dd/MM/yyyy' }}</td>
                  <td>
                    <a class="text-link" [routerLink]="['/shipments', ship.id]"
                      >عرض<app-icon name="arrow"
                    /></a>
                  </td>
                </tr>
              } @empty {
                <tr>
                  <td colspan="7">
                    <div class="empty-state compact">
                      <app-icon name="box" />
                      <h3>لا توجد نتائج</h3>
                      <p>جرّب تغيير البحث أو حالة الشحنة.</p>
                    </div>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
        <div class="pagination">
          <span>{{ data.totalCount | number }} شحنة</span>
          <div>
            <button class="button secondary" [disabled]="page <= 1" (click)="go(-1)">السابق</button
            ><span>صفحة {{ page | number }} من {{ pages() | number }}</span
            ><button class="button secondary" [disabled]="page >= pages()" (click)="go(1)">
              التالي
            </button>
          </div>
        </div>
      }
    </section>`,
})
export class Shipments {
  private http = inject(HttpClient);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private destroy = inject(DestroyRef);
  private generation = 0;
  loading = signal(false);
  error = signal('');
  result = signal<Page<Shipment> | null>(null);
  search = '';
  status = '';
  page = 1;
  statuses = Object.entries(statusNames);
  label = statusLabel;
  tone = statusTone;
  constructor() {
    this.route.queryParamMap.pipe(takeUntilDestroyed()).subscribe((q) => {
      this.search = q.get('search') ?? '';
      this.status = q.get('status') ?? '';
      this.page = Math.max(1, Number(q.get('page')) || 1);
      this.load();
    });
  }
  pages() {
    return Math.max(1, Math.ceil((this.result()?.totalCount ?? 0) / 20));
  }
  apply() {
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { search: this.search.trim() || null, status: this.status || null, page: null },
    });
  }
  reset() {
    this.search = '';
    this.status = '';
    this.apply();
  }
  go(delta: number) {
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { page: this.page + delta },
      queryParamsHandling: 'merge',
    });
  }
  load() {
    const gen = ++this.generation;
    this.loading.set(true);
    this.error.set('');
    let params = new HttpParams().set('page', this.page).set('pageSize', 20);
    if (this.search) params = params.set('search', this.search);
    if (this.status) params = params.set('status', this.status);
    this.http
      .get<Page<Shipment>>('/api/v1/shipments', { params })
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: (data) => {
          if (gen === this.generation) {
            this.result.set(data);
            this.loading.set(false);
          }
        },
        error: (e) => {
          if (gen === this.generation) {
            this.error.set(errorMessage(e));
            this.loading.set(false);
            this.result.set(null);
          }
        },
      });
  }
}
