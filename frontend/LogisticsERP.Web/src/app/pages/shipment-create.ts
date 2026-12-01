import { ShipmentExcelPanel } from '../shared/shipment-excel';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { DecimalPipe } from '@angular/common';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { forkJoin, finalize } from 'rxjs';
import { Operations, Option, operationError } from '../core/operations';
import { Branch, Shipment } from '../core/models';

@Component({
  imports: [ReactiveFormsModule, RouterLink, DecimalPipe, ShipmentExcelPanel],
  template: ` <div class="page-heading">
      <div>
        <span class="eyebrow">بداية رحلة الشحنة</span>
        <h1>إنشاء شحنة</h1>
        <p class="muted">رسوم شحن التاجر تُثبّت وقت الإنشاء حسب تسعير المنطقة.</p>
      </div>
      <a class="button secondary" routerLink="/shipments">الشحنات</a>
    </div>
    <app-shipment-excel kind="creation" [disabled]="busy() || loading() || uncertain()" (busyChange)="busy.set($event)" />
    @if (error()) {
      <p class="notice danger" role="alert">{{ error() }}</p>
    }
    @if (created(); as c) {
      <section class="panel detail-card">
        <h2>تم إنشاء الشحنة بنجاح</h2><a class="button secondary" routerLink="/shipment-print" [queryParams]="{tracking:c.shipment.trackingNo}">طباعة QR والبوليصة</a>
        <p>
          رقم التتبع: <bdi>{{ c.shipment.trackingNo }}</bdi>
        </p>
        <p>رسوم الشحن المثبتة: {{ c.shippingFee | number }} ج.م</p>
        <div class="operation-actions">
          <a class="button primary" [routerLink]="['/shipments', c.shipment.id]">عرض الشحنة</a
          ><a class="button secondary" routerLink="/receiving">استلام الشحنات</a
          ><button class="button secondary" (click)="created.set(null)">إنشاء شحنة أخرى</button>
        </div>
      </section>
    } @else {
      <form [formGroup]="form" (ngSubmit)="submit()" class="panel detail-card">
        @if (uncertain()) {
          <p class="notice warning">
            تعذر تأكيد هل أُنشئت الشحنة. راجع قائمة الشحنات قبل إرسال طلب آخر.
          </p>
          <div class="operation-actions">
            <a routerLink="/shipments" class="button secondary">مراجعة قائمة الشحنات</a
            ><button type="button" class="button secondary" (click)="uncertain.set(false)">
              راجعت القائمة؛ السماح بمحاولة جديدة
            </button>
          </div>
        }
        <h2>التاجر وجهة الشحنة</h2>
        <div class="operation-form-grid">
          <div>
            <label for="merchant">التاجر</label
            ><select id="merchant" formControlName="merchantId" (change)="merchantChanged()">
              <option [ngValue]="0">اختر التاجر</option>
              @for (m of merchants(); track m.id) {
                <option [ngValue]="m.id">{{ m.name }}</option>
              }
            </select>
          </div>
          <div>
            <label for="branchId">فرع الاستلام</label
            ><select id="branchId" formControlName="branchId">
              <option [ngValue]="0">اختر فرعًا مرتبطًا بالتاجر</option>
              @for (b of allowedBranches(); track b.branchId) {
                <option [ngValue]="b.branchId">{{ b.name }}</option>
              }
            </select>
          </div>
          <div>
            <label for="governorate">المحافظة</label
            ><select
              id="governorate"
              formControlName="governorateId"
              (change)="governorateChanged()"
            >
              <option [ngValue]="0">اختر المحافظة</option>
              @for (g of governors(); track g.id) {
                <option [ngValue]="g.id">{{ g.name }}</option>
              }
            </select>
          </div>
          <div>
            <label for="area">المنطقة</label
            ><select id="area" formControlName="areaId">
              <option [ngValue]="0">اختر المنطقة</option>
              @for (a of areas(); track a.id) {
                <option [ngValue]="a.id">{{ a.name }}</option>
              }
            </select>
          </div>
        </div>
        <h2 class="form-section-title">المستلم والطلب</h2>
        <div class="operation-form-grid">
          <div>
            <label for="customer">اسم المستلم</label
            ><input id="customer" formControlName="customerName" maxlength="200" />
          </div>
          <div>
            <label for="phone">هاتف المستلم</label
            ><input id="phone" formControlName="customerMobile" dir="ltr" maxlength="30" />
          </div>
          <div class="span-two">
            <label for="address">العنوان</label
            ><input id="address" formControlName="customerAddress" maxlength="500" />
          </div>
          <div>
            <label for="amount">قيمة البضاعة</label
            ><input
              id="amount"
              formControlName="orderAmount"
              type="number"
              min="0"
              max="9999999999999.99"
              step="0.01"
            />
          </div>
          <div>
            <label for="pieces">عدد القطع</label
            ><input id="pieces" formControlName="itemCount" type="number" min="1" step="1" />
          </div>
          <div>
            <label for="order">رقم طلب التاجر (اختياري)</label
            ><input id="order" formControlName="merchantOrderNo" maxlength="100" />
          </div>
          <div>
            <label for="description">وصف الشحنة (اختياري)</label
            ><input id="description" formControlName="shipmentDescription" maxlength="500" />
          </div>
        </div>
        @if (form.invalid && form.touched) {
          <p class="field-error">
            املأ الحقول المطلوبة، واختر فرعًا ومنطقة صالحين، وقيمة بضاعة حتى منزلتين عشريتين وعدد
            قطع صحيح.
          </p>
        }
        <div class="operation-actions">
          <button
            class="button primary"
            type="submit"
            [disabled]="busy() || loading() || uncertain()"
          >
            {{ busy() ? 'جارٍ الإنشاء…' : 'إنشاء الشحنة' }}</button
          ><span class="muted">{{
            loading() ? 'جارٍ تحميل الاختيارات…' : 'يجب أن يكون للتاجر سعر نشط في المنطقة المختارة.'
          }}</span>
        </div>
      </form>
    }`,
})
export class ShipmentCreate {
  private http = inject(HttpClient);
  private ops = inject(Operations);
  private destroy = inject(DestroyRef);
  merchants = signal<Option[]>([]);
  branches = signal<Branch[]>([]);
  allowedBranches = signal<Branch[]>([]);
  governors = signal<Option[]>([]);
  areas = signal<Option[]>([]);
  error = signal('');
  uncertain = signal(false);
  busy = signal(false);
  loading = signal(true);
  created = signal<{ shipment: Shipment; shippingFee: number } | null>(null);
  private merchantGeneration = 0;
  private areaGeneration = 0;
  form = inject(FormBuilder).nonNullable.group({
    merchantId: [0, Validators.min(1)],
    branchId: [0, Validators.min(1)],
    governorateId: [0, Validators.min(1)],
    areaId: [0, Validators.min(1)],
    customerName: ['', [Validators.required, Validators.pattern(/\S/), Validators.maxLength(200)]],
    customerMobile: ['', [Validators.required, Validators.pattern(/\S/), Validators.maxLength(30)]],
    customerAddress: [
      '',
      [Validators.required, Validators.pattern(/\S/), Validators.maxLength(500)],
    ],
    orderAmount: [
      0,
      [
        Validators.required,
        Validators.min(0),
        Validators.max(9999999999999.99),
        Validators.pattern(/^\d+(\.\d{1,2})?$/),
      ],
    ],
    itemCount: [1, [Validators.required, Validators.min(1), Validators.pattern(/^[1-9]\d*$/)]],
    merchantOrderNo: ['', Validators.maxLength(100)],
    shipmentDescription: ['', Validators.maxLength(500)],
  });
  canLeave() { return !this.busy(); }
  constructor() {
    forkJoin({
      merchants: this.ops.all<Option>('/api/v1/parties/merchants?isActive=true'),
      branches: this.ops.all<Branch>('/api/v1/core/branches?isActive=true'),
      geography: this.ops.all<{ governorateId: number; nameAr: string | null; nameEn: string }>(
        '/api/v1/core/governorates?isActive=true',
      ),
    })
      .pipe(takeUntilDestroyed())
      .subscribe({
        next: (r) => {
          this.merchants.set(r.merchants);
          this.branches.set(r.branches);
          this.governors.set(
            r.geography.map((g) => ({ id: g.governorateId, name: g.nameAr || g.nameEn })),
          );
          this.loading.set(false);
        },
        error: (e) => {
          this.error.set(operationError(e));
          this.loading.set(false);
        },
      });
  }
  merchantChanged() {
    const gen = ++this.merchantGeneration;
    this.form.controls.branchId.setValue(0);
    this.allowedBranches.set([]);
    const id = this.form.controls.merchantId.value;
    if (!id) return;
    this.http
      .get<{ branchId: number; isActive: boolean }[]>(`/api/v1/parties/merchants/${id}/branches`)
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: (links) => {
          if (gen !== this.merchantGeneration) return;
          this.allowedBranches.set(
            this.branches().filter((b) =>
              links.some((l) => l.branchId === b.branchId && l.isActive),
            ),
          );
        },
        error: (e) => {
          if (gen === this.merchantGeneration) this.error.set(operationError(e));
        },
      });
  }
  governorateChanged() {
    const gen = ++this.areaGeneration;
    this.form.controls.areaId.setValue(0);
    this.areas.set([]);
    const id = this.form.controls.governorateId.value;
    if (!id) return;
    this.ops
      .all<{ areaId: number; nameAr: string | null; nameEn: string }>(
        `/api/v1/core/areas?isActive=true&governorateId=${id}`,
      )
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: (a) => {
          if (gen === this.areaGeneration)
            this.areas.set(a.map((x) => ({ id: x.areaId, name: x.nameAr || x.nameEn })));
        },
        error: (e) => {
          if (gen === this.areaGeneration) this.error.set(operationError(e));
        },
      });
  }
  submit() {
    if (this.busy() || this.loading() || this.uncertain()) return;
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.error.set('');
    this.busy.set(true);
    const v = this.form.getRawValue();
    this.http
      .post<{ shipment: Shipment; shippingFee: number }>('/api/v1/shipments', {
        ...v,
        customerName: v.customerName.trim(),
        customerMobile: v.customerMobile.trim(),
        customerAddress: v.customerAddress.trim(),
        merchantOrderNo: v.merchantOrderNo.trim() || null,
        shipmentDescription: v.shipmentDescription.trim() || null,
      })
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroy),
      )
      .subscribe({
        next: (c) => {
          this.created.set(c);
          this.form.reset();
          this.allowedBranches.set([]);
          this.areas.set([]);
        },
        error: (e) => {
          if (e.status === 0 || e.status >= 500) this.uncertain.set(true);
          this.error.set(operationError(e));
        },
      });
  }
}

