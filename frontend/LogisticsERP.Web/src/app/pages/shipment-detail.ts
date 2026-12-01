import { ShipmentTrackingPanel } from '../shared/shipment-tracking';
import { Component, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { forkJoin } from 'rxjs';
import { Auth, errorMessage } from '../core/auth';
import { deliveryPermissions } from '../core/delivery';
import { cashPermissions } from '../core/cash';
import { returnPermissions } from '../core/returns';
import { Shipment, statusLabel, statusTone } from '../core/models';
import { Icon } from '../shared/icon';
interface History {
  id: number;
  toStatus: string;
  changedAt: string;
  notes: string | null;
}
@Component({
  imports: [ShipmentTrackingPanel, DatePipe, DecimalPipe, RouterLink, Icon],
  template: ` <a routerLink="/shipments" class="text-link back-link"
      ><app-icon name="arrow" />العودة للشحنات</a
    >
    @if (error()) {
      <p class="notice danger" role="alert">{{ error() }}</p>
    }
    @if (loading()) {
      <div class="loading-block" role="status">
        <span class="spinner"></span>جارٍ تحميل تفاصيل الشحنة…
      </div>
    }
    @if (ship(); as s) {<app-shipment-tracking [id]="s.id"/><a class="button secondary" routerLink="/shipment-print" [queryParams]="{tracking:s.trackingNo}">طباعة QR / بوليصة الشحنة</a>
      <div class="page-heading">
        <div>
          <span class="eyebrow">تفاصيل الشحنة</span>
          <h1>
            <bdi>{{ s.trackingNo }}</bdi>
          </h1>
          <p class="muted">أُنشئت {{ s.createdAt | date: 'dd/MM/yyyy · HH:mm' }}</p>
        </div>
        <span [class]="'badge large ' + tone(s.status)">{{ label(s.status) }}</span>
      </div>
      @if (canDeliver()) {
        <a
          class="button secondary"
          routerLink="/delivery"
          [queryParams]="{ tracking: s.trackingNo }"
          >الإسناد والتوصيل</a
        >
      }
      @if (canCollect()) {
        <a
          class="button secondary"
          routerLink="/collections"
          [queryParams]="{ tracking: s.trackingNo }"
          >تحصيل الشحنة</a
        >
      }
        @if (canReturns()) {
          <a
            class="button secondary"
            routerLink="/returns"
            [queryParams]="{
              tracking: s.trackingNo,
              kind: s.status === 'DELIVERED' ? 'post' : 'normal',
            }"
            >مرتجع الشحنة</a
          >
        }
      <div class="detail-grid">
        <section class="panel detail-card">
          <h2>بيانات المستلم</h2>
          <dl>
            <dt>الاسم</dt>
            <dd>{{ s.customerName }}</dd>
            <dt>الهاتف</dt>
            <dd>
              <bdi>{{ s.customerMobile }}</bdi>
            </dd>
            <dt>العنوان</dt>
            <dd>{{ s.customerAddress }}</dd>
          </dl>
        </section>
        <section class="panel detail-card">
          <h2>بيانات الطلب</h2>
          <dl>
            <dt>قيمة البضاعة</dt>
            <dd>{{ s.orderAmount | number }} ج.م</dd>
            <dt>عدد القطع</dt>
            <dd>{{ s.itemCount | number }}</dd>
            <dt>الفرع</dt>
            <dd>فرع رقم {{ s.branchId }}</dd>
            <dt>التاجر</dt>
            <dd>تاجر رقم {{ s.merchantId }}</dd>
          </dl>
        </section>
      </div>
      <section class="panel">
        <div class="panel-heading">
          <div>
            <h2>سجل رحلة الشحنة</h2>
            <p>الحالات المسجلة في النظام</p>
          </div>
          <app-icon name="clock" />
        </div>
        <ol class="timeline">
          @for (item of history(); track item.id) {
            <li>
              <span class="timeline-dot"></span>
              <div>
                <strong>{{ label(item.toStatus) }}</strong
                ><time>{{ item.changedAt | date: 'dd/MM/yyyy · HH:mm' }}</time>
                @if (item.notes) {
                  <p>{{ item.notes }}</p>
                }
              </div>
            </li>
          } @empty {
            <li>لا توجد تغييرات حالة مسجلة.</li>
          }
        </ol>
      </section>
    }`,
})
export class ShipmentDetail {
  canReturns() {
    return returnPermissions.some((p) => this.auth.has(p));
  }
  canCollect() {
    return cashPermissions.some((p) => this.auth.has(p));
  }
  auth = inject(Auth);
  canDeliver() {
    return deliveryPermissions.some((p) => this.auth.has(p));
  }
  ship = signal<Shipment | null>(null);
  history = signal<History[]>([]);
  loading = signal(true);
  error = signal('');
  label = statusLabel;
  tone = statusTone;
  constructor() {
    const id = inject(ActivatedRoute).snapshot.paramMap.get('id');
    const http = inject(HttpClient);
    forkJoin({
      ship: http.get<Shipment>(`/api/v1/shipments/${id}`),
      history: http.get<History[]>(`/api/v1/shipments/${id}/history`),
    })
      .pipe(takeUntilDestroyed())
      .subscribe({
        next: (r) => {
          this.ship.set(r.ship);
          this.history.set(r.history);
          this.loading.set(false);
        },
        error: (e) => {
          this.error.set(errorMessage(e));
          this.loading.set(false);
        },
      });
  }
}


