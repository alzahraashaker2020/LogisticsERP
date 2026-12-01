import { ActionExcelPanel } from '../shared/action-excel';
import { Component, DestroyRef, HostListener, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { forkJoin, of, switchMap, Observable } from 'rxjs';
import { Auth } from '../core/auth';
import { Operations, VersionedShipment } from '../core/operations';
import { DeliveryApi, Attempt } from '../core/delivery';
import { Balance, CashApi, Charge, cashError, moneyCents, uncertain } from '../core/cash';
import { statusLabel } from '../core/models';
@Component({
  imports: [FormsModule, DatePipe, DecimalPipe, RouterLink, ActionExcelPanel],
  template: `
    <div class="page-heading">
      <div>
        <span class="eyebrow">النقدية المحصلة من العميل</span>
        <h1>تحصيل الشحنات</h1>
        <p class="muted">قيمة البضاعة ورسوم الشحن تُسجلان كلٌ على حدة.</p>
      </div>
      <a routerLink="/cash-handovers" class="button secondary">العهدة النقدية</a>
      @if (auth.has('OPS_COLLECTIONS_CREATE') || auth.has('OPS_SHIPPING_FEES_COLLECT')) {
        <a routerLink="/bulk-collections" class="button primary">تحصيل عدة شحنات</a>
      }
    </div>
    <section class="panel detail-card">
      <form class="scan-form" (ngSubmit)="search()">
        <label for="cashTracking">رقم تتبع الشحنة</label>
        <div class="scan-input">
          <input
            id="cashTracking"
            name="tracking"
            [ngModelOptions]="{ standalone: true }"
            [(ngModel)]="tracking"
            dir="ltr"
            [disabled]="busy() || !!pending()"
          /><button class="button primary" [disabled]="busy() || !!pending() || !tracking.trim()">
            قراءة الشحنة
          </button>
        </div>
      </form>
    </section>
    <app-action-excel family="collections" [disabled]="busy() || !!pending()" (busyChange)="busy.set($event)" />
    @if (error()) {
      <p class="notice danger" role="alert">{{ error() }}</p>
    }
    @if (message()) {
      <p class="notice success" role="status">{{ message() }}</p>
    }
    @if (pending(); as p) {
      <section class="panel detail-card shipment-panel">
        <h2>طلب تحصيل يحتاج التحقق</h2>
        <p>
          المبلغ {{ p.amount | number: '1.2-2' }} ج.م ·
          {{ p.kind === 'GOODS' ? 'قيمة البضاعة' : 'رسوم الشحن' }}
        </p>
        <p class="muted">
          لا تبدأ طلبًا جديدًا. الزر التالي يعيد نفس الطلب بنفس رقمه بدون تكرار القيد.
        </p>
        <button class="button secondary" (click)="retry()" [disabled]="busy()">
          التحقق من نتيجة التحصيل
        </button>
      </section>
    }
    @if (current(); as row) {
      <section class="panel detail-card shipment-panel">
        <h2>
          <bdi>{{ row.shipment.trackingNo }}</bdi>
        </h2>
        <p>
          {{ row.shipment.customerName }} · {{ label(row.shipment.status) }} · فرع
          {{ row.shipment.branchId }}
        </p>
      </section>
      @if (balance(); as b) {
        <section class="panel detail-card shipment-panel">
          <h2>تحصيل قيمة البضاعة</h2>
          <div class="cash-totals">
            <div>
              <small>قيمة البضاعة</small><strong>{{ b.orderAmount | number: '1.2-2' }} ج.م</strong>
            </div>
            <div>
              <small>المحصّل</small><strong>{{ b.collectedAmount | number: '1.2-2' }} ج.م</strong>
            </div>
            <div>
              <small>المتبقي</small><strong>{{ b.remainingAmount | number: '1.2-2' }} ج.م</strong>
            </div>
          </div>
          @if (auth.has('OPS_COLLECTIONS_CREATE')) {
            <div class="operation-form-grid">
              <div>
                <label for="goodsAmount">مبلغ تحصيل البضاعة</label
                ><input
                  id="goodsAmount"
                  inputmode="decimal"
                  [(ngModel)]="goodsAmount"
                  [disabled]="busy() || blocked() || !!pending()"
                  placeholder="0.00"
                />
              </div>
              <div>
                <label for="goodsRef">مرجع تحصيل البضاعة (اختياري)</label
                ><input
                  id="goodsRef"
                  [(ngModel)]="goodsRef"
                  maxlength="100"
                  [disabled]="busy() || blocked() || !!pending()"
                />
              </div>
            </div>
            <button
              class="button primary"
              (click)="collect('GOODS')"
              [disabled]="
                busy() ||
                blocked() ||
                !!pending() ||
                row.shipment.status !== 'DELIVERED' ||
                !deliveredAttempt() ||
                b.remainingAmount <= 0
              "
            >
              تسجيل تحصيل البضاعة
            </button>
            <p class="muted">
              التحصيل بعد التسليم الناجح، ويُربط بمحاولة التسليم. التحصيل الجزئي متاح دون تجاوز
              المتبقي.
            </p>
          }
          <div class="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>رقم التحصيل</th>
                  <th>المبلغ</th>
                  <th>صاحب العهدة</th>
                  <th>المتاح للتسليم</th>
                  <th>الوقت</th>
                  <th>المرجع</th>
                </tr>
              </thead>
              <tbody>
                @for (c of b.collections; track c.id) {
                  <tr>
                    <td>{{ c.id }}</td>
                    <td>{{ c.amount | number: '1.2-2' }}</td>
                    <td>
                      {{ c.holderType === 'COURIER' ? 'مندوب' : 'وكيل' }}
                      {{ c.courierId ?? c.agentId }}
                    </td>
                    <td>{{ c.availableAmount | number: '1.2-2' }}</td>
                    <td>{{ c.collectionAt | date: 'dd/MM/yyyy HH:mm' }}</td>
                    <td>{{ c.referenceNo || '—' }}</td>
                  </tr>
                } @empty {
                  <tr>
                    <td colspan="6" class="table-empty">لا توجد تحصيلات للبضاعة.</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </section>
      }
      @if (charge(); as c) {
        <section class="panel detail-card shipment-panel">
          <h2>تحصيل رسوم الشحن</h2>
          <div class="cash-totals">
            <div>
              <small>رسوم الشحن</small><strong>{{ c.feeDue | number: '1.2-2' }} ج.م</strong>
            </div>
            <div>
              <small>المحصّل من العميل</small
              ><strong>{{ c.customerCollected | number: '1.2-2' }} ج.م</strong>
            </div>
            <div>
              <small>المحمّل على التاجر</small
              ><strong>{{ c.merchantCharged | number: '1.2-2' }} ج.م</strong>
            </div>
            <div>
              <small>المتبقي</small><strong>{{ c.outstandingAmount | number: '1.2-2' }} ج.م</strong>
            </div>
          </div>
          <p class="muted">
            نصيب المندوب/الوكيل {{ c.holderShare | number: '1.2-2' }} ج.م، ونصيب الشركة
            {{ c.companyShare | number: '1.2-2' }} ج.م. التكلفة قيمة ثابتة حسب تسعير المنطقة.
          </p>
          @if (auth.has('OPS_SHIPPING_FEES_COLLECT')) {
            <div class="operation-form-grid">
              <div>
                <label for="feeAmount">مبلغ تحصيل رسوم الشحن</label
                ><input
                  id="feeAmount"
                  inputmode="decimal"
                  [(ngModel)]="feeAmount"
                  [disabled]="busy() || blocked() || !!pending()"
                />
              </div>
              <div>
                <label for="feeRef">مرجع رسوم الشحن (اختياري)</label
                ><input
                  id="feeRef"
                  [(ngModel)]="feeRef"
                  maxlength="100"
                  [disabled]="busy() || blocked() || !!pending()"
                />
              </div>
            </div>
            <button
              class="button primary"
              (click)="collect('FEE')"
              [disabled]="
                busy() ||
                blocked() ||
                !!pending() ||
                !!c.finalizedAt ||
                !c.holderType ||
                c.outstandingAmount <= 0
              "
            >
              تسجيل تحصيل رسوم الشحن
            </button>
            <p class="muted">
              الخادم يراجع استحقاق الرسوم، والمبالغ المحصلة أو المحملة على التاجر.
            </p>
          }
          <div class="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>رقم التحصيل</th>
                  <th>المبلغ</th>
                  <th>المتاح للتسليم</th>
                  <th>الوقت</th>
                </tr>
              </thead>
              <tbody>
                @for (f of c.collections; track f.id) {
                  <tr>
                    <td>{{ f.id }}</td>
                    <td>{{ f.amount | number: '1.2-2' }}</td>
                    <td>{{ f.availableAmount | number: '1.2-2' }}</td>
                    <td>{{ f.collectionAt | date: 'dd/MM/yyyy HH:mm' }}</td>
                  </tr>
                } @empty {
                  <tr>
                    <td colspan="4" class="table-empty">لا توجد تحصيلات لرسوم الشحن.</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </section>
      }
      @if (auth.has('OPS_COLLECTIONS_CREATE') && !auth.has('OPS_DELIVERY_READ')) {
        <p class="notice">قراءة محاولات التوصيل مطلوبة لربط تحصيل البضاعة بمحاولة التسليم.</p>
      }
    }
  `,
})
export class CashCollections {
  auth = inject(Auth);
  private ops = inject(Operations);
  private api = inject(CashApi);
  private delivery = inject(DeliveryApi);
  private destroy = inject(DestroyRef);
  current = signal<VersionedShipment | null>(null);
  balance = signal<Balance | null>(null);
  charge = signal<Charge | null>(null);
  attempts = signal<Attempt[]>([]);
  busy = signal(false);
  blocked = signal(false);
  error = signal('');
  message = signal('');
  pending = signal<{
    kind: 'GOODS' | 'FEE';
    row: VersionedShipment;
    amount: number;
    requestId: string;
    referenceNo: string | null;
    deliveryAttemptId: number;
  } | null>(null);
  tracking = '';
  goodsAmount = '';
  goodsRef = '';
  feeAmount = '';
  feeRef = '';
  label = statusLabel;
  constructor() {
    this.tracking = inject(ActivatedRoute).snapshot.queryParamMap.get('tracking') ?? '';
    if (this.tracking) this.search();
  }
  @HostListener('window:beforeunload', ['$event']) unload(e: BeforeUnloadEvent) {
    if (this.busy() || this.pending()) e.preventDefault();
  }
  canLeave() {
    if (!this.auth.signedIn() || (!this.busy() && !this.pending())) return true;
    this.error.set('انتظر انتهاء الطلب أو تحقق من نتيجته قبل مغادرة الشاشة.');
    return false;
  }
  deliveredAttempt() {
    return this.attempts().find((a) => a.resultCode === 'DELIVERED');
  }
  private read(row: VersionedShipment) {
    return forkJoin({
      row: of(row),
      balance: this.auth.has('OPS_COLLECTIONS_READ') ? this.api.balance(row.shipment.id) : of(null),
      charge: this.auth.has('OPS_SHIPPING_FEES_READ') ? this.api.charge(row.shipment.id) : of(null),
      attempts: this.auth.has('OPS_DELIVERY_READ')
        ? this.delivery.attempts(row.shipment.id)
        : of([] as Attempt[]),
    });
  }
  private apply(data: {
    row: VersionedShipment;
    balance: Balance | null;
    charge: Charge | null;
    attempts: Attempt[];
  }) {
    this.current.set(data.row);
    this.balance.set(data.balance);
    this.charge.set(data.charge);
    this.attempts.set(data.attempts);
    this.blocked.set(false);
    this.goodsAmount = '';
    this.feeAmount = '';
  }
  search() {
    if (this.busy() || this.pending() || !this.tracking.trim()) return;
    this.busy.set(true);
    this.error.set('');
    this.message.set('');
    this.current.set(null);
    this.balance.set(null);
    this.charge.set(null);
    this.attempts.set([]);
    this.ops
      .find(this.tracking.trim())
      .pipe(
        switchMap((row) => this.read(row)),
        takeUntilDestroyed(this.destroy),
      )
      .subscribe({
        next: (data) => {
          this.apply(data);
          this.busy.set(false);
        },
        error: (e) => {
          this.busy.set(false);
          this.error.set(cashError(e));
        },
      });
  }
  collect(kind: 'GOODS' | 'FEE') {
    const row = this.current();
    if (
      !row ||
      this.busy() ||
      this.blocked() ||
      this.pending() ||
      !this.auth.has(kind === 'GOODS' ? 'OPS_COLLECTIONS_CREATE' : 'OPS_SHIPPING_FEES_COLLECT')
    )
      return;
    const cents = moneyCents(kind === 'GOODS' ? this.goodsAmount : this.feeAmount),
      reference = (kind === 'GOODS' ? this.goodsRef : this.feeRef).trim();
    const cap =
      kind === 'GOODS' ? this.balance()?.remainingAmount : this.charge()?.outstandingAmount;
    if (
      cents === null ||
      cap === undefined ||
      cents > Math.round(cap * 100) ||
      reference.length > 100
    ) {
      this.error.set('اكتب مبلغًا موجبًا بمنزلتين عشريتين لا يتجاوز الرصيد، ومرجعًا حتى ١٠٠ حرف.');
      return;
    }
    if (kind === 'GOODS' && (row.shipment.status !== 'DELIVERED' || !this.deliveredAttempt())) {
      this.error.set('التحصيل يحتاج محاولة تسليم ناجحة.');
      return;
    }
    if (kind === 'FEE' && (!this.charge()?.holderType || this.charge()?.finalizedAt)) {
      this.error.set('رسوم الشحن غير متاحة للتحصيل بالحالة الحالية.');
      return;
    }
    this.pending.set({
      kind,
      row,
      amount: cents / 100,
      requestId: crypto.randomUUID(),
      referenceNo: reference || null,
      deliveryAttemptId: this.deliveredAttempt()?.id ?? 0,
    });
    this.retry();
  }
  retry() {
    const p = this.pending();
    if (!p || this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    this.message.set('');
    const request: Observable<unknown> =
      p.kind === 'GOODS' ? this.api.collect(p.row, p) : this.api.collectFee(p.row, p);
    request
      .pipe(
        switchMap(() => {
          this.pending.set(null);
          this.blocked.set(true);
          this.message.set('تم تسجيل التحصيل.');
          return this.ops.detail(p.row.shipment.id).pipe(switchMap((row) => this.read(row)));
        }),
        takeUntilDestroyed(this.destroy),
      )
      .subscribe({
        next: (data) => {
          this.apply(data);
          this.busy.set(false);
        },
        error: (e) => {
          this.busy.set(false);
          this.blocked.set(true);
          if (!uncertain(e)) this.pending.set(null);
          this.error.set(cashError(e) + (this.pending() ? '' : ' أعد قراءة الشحنة قبل طلب جديد.'));
        },
      });
  }
}


