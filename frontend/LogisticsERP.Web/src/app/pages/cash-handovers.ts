import { ActionExcelPanel } from '../shared/action-excel';
import { Component, DestroyRef, HostListener, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { DatePipe, DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { firstValueFrom, forkJoin, of, switchMap } from 'rxjs';
import { ShipmentPicker } from '../shared/shipment-picker';
import { Auth } from '../core/auth';
import { Operations } from '../core/operations';
import { DeliveryApi, Assignment } from '../core/delivery';
import {
  CashApi,
  CashLine,
  Handover,
  HandoverDetails,
  HandoverRequest,
  cashError,
  lineValidation,
  moneyCents,
  uncertain,
} from '../core/cash';
@Component({
  imports: [FormsModule, DatePipe, DecimalPipe, RouterLink, ShipmentPicker, ActionExcelPanel],
  template: `
    <div class="page-heading">
      <div>
        <span class="eyebrow">استلام النقدية داخل الفرع</span>
        <h1>العهدة النقدية</h1>
        <p class="muted">تجهيز العهدة، تقديمها، ثم تأكيد استلام المبلغ المتوقع بالكامل.</p>
      </div>
      <a routerLink="/collections" class="button secondary">تحصيل الشحنات</a>
    </div>
    <app-action-excel family="handovers" [disabled]="busy() || !!pending()" (busyChange)="busy.set($event)" (executed)="loadList()" />
    @if (error()) {
      <p class="notice danger" role="alert">{{ error() }}</p>
    }
    @if (message()) {
      <p class="notice success" role="status">{{ message() }}</p>
    }
    @if (pending(); as p) {
      <section class="panel detail-card">
        <h2>طلب عهدة يحتاج التحقق</h2>
        <p>نتيجة إنشاء العهدة غير مؤكدة. أعد نفس الطلب المحفوظ، بدون إنشاء رقم طلب آخر.</p>
        <button class="button secondary" (click)="retryCreate()" [disabled]="busy()">
          التحقق من إنشاء العهدة
        </button>
      </section>
    }
    @if (auth.has('OPS_CASH_HANDOVERS_CREATE')) {
      <section class="panel detail-card shipment-panel">
        <h2>تجهيز عهدة جديدة</h2>
        <app-shipment-picker [disabled]="busy() || !!pending()" (add)="addShipments($event)" />
        @if (readResults().length) {
          <ul class="batch-read-results">
            @for (r of readResults(); track r.tracking) {
              <li>
                <bdi>{{ r.tracking }}</bdi
                >: {{ r.note }}
              </li>
            }
          </ul>
        }
        <form class="scan-form" (ngSubmit)="addShipment()">
          <label for="handoverTracking">رقم تتبع الشحنة لإضافة التحصيلات</label>
          <div class="scan-input">
            <input
              id="handoverTracking"
              name="tracking"
              [ngModelOptions]="{ standalone: true }"
              [(ngModel)]="tracking"
              dir="ltr"
              [disabled]="busy() || !!pending()"
            /><button
              class="button secondary"
              [disabled]="busy() || !!pending() || !tracking.trim()"
            >
              إضافة التحصيلات
            </button>
          </div>
        </form>
        <p class="muted">
          تُضاف المبالغ المتاحة من الشحنة؛ اختَر البنود والمبلغ الذي ستسلّمه من كل بند. لا يمكن خلط
          الفروع أو أصحاب العهدة.
        </p>
        <div class="table-wrap">
          <table>
            <thead>
              <tr>
                <th>اختيار</th>
                <th>الشحنة</th>
                <th>النوع</th>
                <th>البند</th>
                <th>الفرع والطرف</th>
                <th>المتاح</th>
                <th>مبلغ التسليم</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              @for (l of lines(); track l.key) {
                <tr>
                  <td>
                    <input
                      type="checkbox"
                      [(ngModel)]="l.selected"
                      [attr.aria-label]="'اختيار بند ' + l.key"
                      [disabled]="busy() || !!pending()"
                    />
                  </td>
                  <td>
                    <bdi>{{ l.tracking }}</bdi>
                  </td>
                  <td>{{ l.kind === 'GOODS' ? 'بضاعة' : 'رسوم شحن' }}</td>
                  <td>{{ l.id }}</td>
                  <td>
                    فرع {{ l.branchId }} · {{ l.holderType === 'COURIER' ? 'مندوب' : 'وكيل' }}
                    {{ l.holderId }}
                  </td>
                  <td>{{ l.available | number: '1.2-2' }}</td>
                  <td>
                    <input
                      class="cash-line-amount"
                      inputmode="decimal"
                      [(ngModel)]="l.amount"
                      [attr.aria-label]="'مبلغ بند ' + l.key"
                      [disabled]="busy() || !!pending()"
                    />
                  </td>
                  <td>
                    <button
                      class="text-link"
                      (click)="remove(l.key)"
                      [disabled]="busy() || !!pending()"
                      [attr.aria-label]="'حذف بند ' + l.key"
                    >
                      حذف
                    </button>
                  </td>
                </tr>
              } @empty {
                <tr>
                  <td colspan="8" class="table-empty">
                    أضف الشحنات التي تحمل مبالغ محصلة ومتاحة للتسليم.
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
        <div class="operation-actions">
          <strong>الإجمالي المحدد: {{ total() | number: '1.2-2' }} ج.م</strong
          ><button
            class="button primary"
            (click)="create()"
            [disabled]="busy() || !!pending() || !lines().length"
          >
            إنشاء مسودة العهدة</button
          ><button
            class="button secondary"
            (click)="clearLines()"
            [disabled]="busy() || !!pending() || !lines().length"
          >
            تفريغ البنود وإعادة قراءتها
          </button>
        </div>
        @if (!auth.has('OPS_COLLECTIONS_READ')) {
          <p class="notice">إضافة تحصيل البضاعة تحتاج صلاحية قراءة التحصيلات.</p>
        }
        @if (auth.has('OPS_SHIPPING_FEES_READ') && !auth.has('OPS_ASSIGNMENTS_READ')) {
          <p class="notice">إضافة رسوم الشحن تحتاج قراءة الإسناد لتحديد صاحب العهدة.</p>
        }
      </section>
    }
    @if (selected(); as s) {
      <section class="panel detail-card shipment-panel">
        <div class="panel-heading">
          <h2>العهدة {{ s.details.handover.handoverNo }}</h2>
          <span class="badge">{{ state(s.details.handover.status) }}</span>
        </div>
        <dl class="assignment-summary">
          <dt>الفرع والطرف</dt>
          <dd>
            فرع {{ s.details.handover.branchId }} ·
            {{ s.details.handover.holderType === 'COURIER' ? 'مندوب' : 'وكيل' }}
            {{ s.details.handover.courierId ?? s.details.handover.agentId }}
          </dd>
          <dt>المبلغ المتوقع</dt>
          <dd>{{ s.details.handover.expectedAmount | number: '1.2-2' }} ج.م</dd>
          <dt>المبلغ المستلم</dt>
          <dd>{{ s.details.handover.confirmedAmount | number: '1.2-2' }} ج.م</dd>
          <dt>وقت الاستلام</dt>
          <dd>{{ s.details.handover.confirmedAt | date: 'dd/MM/yyyy HH:mm' }}</dd>
          <dt>الموظف المستلم</dt>
          <dd>{{ s.details.handover.receivedByUserId ?? '—' }}</dd>
        </dl>
        <div class="table-wrap">
          <table>
            <thead>
              <tr>
                <th>النوع</th>
                <th>رقم التحصيل</th>
                <th>المبلغ</th>
              </tr>
            </thead>
            <tbody>
              @for (l of s.details.lines; track l.id) {
                <tr>
                  <td>بضاعة</td>
                  <td>{{ l.collectionId }}</td>
                  <td>{{ l.amount | number: '1.2-2' }}</td>
                </tr>
              }
              @for (l of s.details.shippingFeeLines; track l.id) {
                <tr>
                  <td>رسوم شحن</td>
                  <td>{{ l.shippingFeeCollectionId }}</td>
                  <td>{{ l.amount | number: '1.2-2' }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
        <div class="operation-actions">
          @if (auth.has('OPS_CASH_HANDOVERS_SUBMIT') && s.details.handover.status === 'DRAFT') {
            <button
              class="button primary"
              (click)="transition('submit')"
              [disabled]="busy() || blocked() || !!pending()"
            >
              تقديم العهدة للاستلام
            </button>
          }
          @if (auth.has('OPS_CASH_HANDOVERS_READ')) {
            <button
              class="button secondary"
              (click)="open(s.details.handover.id)"
              [disabled]="busy() || !!pending()"
            >
              تحديث العهدة
            </button>
          }
        </div>
        @if (auth.has('OPS_CASH_HANDOVERS_CONFIRM') && s.details.handover.status === 'SUBMITTED') {
          <label for="receivedCash">المبلغ المستلم فعليًا</label
          ><input
            id="receivedCash"
            inputmode="decimal"
            [(ngModel)]="received"
            [disabled]="busy() || blocked() || !!pending()"
          />
          <p class="muted">يجب أن يطابق المتوقع تمامًا. العجز والزيادة يحتاجان معالجة مستقلة.</p>
          <button
            class="button primary"
            (click)="transition('confirm')"
            [disabled]="busy() || blocked() || !!pending()"
          >
            تأكيد استلام العهدة
          </button>
        }
      </section>
    }
    @if (auth.has('OPS_CASH_HANDOVERS_READ')) {
      <section class="panel shipment-panel">
        <div class="panel-heading">
          <h2>سجل العهد النقدية</h2>
          <div>
            <label for="handoverState">حالة العهدة</label
            ><select
              id="handoverState"
              [(ngModel)]="status"
              (ngModelChange)="page.set(1); loadList()"
              [disabled]="loadingList() || busy()"
            >
              <option value="">كل الحالات</option>
              <option value="DRAFT">مسودة</option>
              <option value="SUBMITTED">مقدمة للاستلام</option>
              <option value="CONFIRMED">مستلمة</option>
            </select>
          </div>
        </div>
        @if (listError()) {
          <p class="notice danger" role="alert">{{ listError() }}</p>
        }
        <div class="table-wrap">
          <table>
            <thead>
              <tr>
                <th>رقم العهدة</th>
                <th>الفرع</th>
                <th>الطرف</th>
                <th>المتوقع</th>
                <th>الحالة</th>
                <th>وقت الإنشاء</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              @for (h of handovers(); track h.id) {
                <tr>
                  <td>
                    <bdi>{{ h.handoverNo }}</bdi>
                  </td>
                  <td>{{ h.branchId }}</td>
                  <td>
                    {{ h.holderType === 'COURIER' ? 'مندوب' : 'وكيل' }}
                    {{ h.courierId ?? h.agentId }}
                  </td>
                  <td>{{ h.expectedAmount | number: '1.2-2' }}</td>
                  <td>{{ state(h.status) }}</td>
                  <td>{{ h.createdAt | date: 'dd/MM/yyyy HH:mm' }}</td>
                  <td>
                    <button
                      class="text-link"
                      (click)="open(h.id)"
                      [disabled]="busy() || !!pending()"
                      [attr.aria-label]="'عرض العهدة ' + h.handoverNo"
                    >
                      عرض
                    </button>
                  </td>
                </tr>
              } @empty {
                <tr>
                  <td colspan="7" class="table-empty">
                    {{ loadingList() ? 'جارٍ قراءة العهد…' : 'لا توجد عهد بهذه الحالة.' }}
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
        <div class="operation-actions">
          <button
            class="button secondary"
            (click)="navigate(-1)"
            [disabled]="loadingList() || page() <= 1"
          >
            السابق</button
          ><span>صفحة {{ page() }} · {{ count() }} عهدة</span
          ><button
            class="button secondary"
            (click)="navigate(1)"
            [disabled]="loadingList() || page() * 25 >= count()"
          >
            التالي</button
          ><button class="button secondary" (click)="loadList()" [disabled]="loadingList()">
            تحديث القائمة
          </button>
        </div>
      </section>
    }
  `,
})
export class CashHandovers {
  readResults = signal<{ tracking: string; note: string }[]>([]);
  auth = inject(Auth);
  private ops = inject(Operations);
  private api = inject(CashApi);
  private delivery = inject(DeliveryApi);
  private destroy = inject(DestroyRef);
  lines = signal<CashLine[]>([]);
  selected = signal<{ details: HandoverDetails; etag: string } | null>(null);
  pending = signal<HandoverRequest | null>(null);
  busy = signal(false);
  blocked = signal(false);
  error = signal('');
  message = signal('');
  handovers = signal<Handover[]>([]);
  loadingList = signal(false);
  listError = signal('');
  page = signal(1);
  count = signal(0);
  tracking = '';
  received = '';
  status = '';
  constructor() {
    this.loadList();
  }
  @HostListener('window:beforeunload', ['$event']) unload(e: BeforeUnloadEvent) {
    if (this.busy() || this.pending()) e.preventDefault();
  }
  canLeave() {
    if (!this.auth.signedIn() || (!this.busy() && !this.pending())) return true;
    this.error.set('انتظر انتهاء الطلب أو تحقق من نتيجته قبل مغادرة الشاشة.');
    return false;
  }
  state(s: string) {
    return s === 'DRAFT'
      ? 'مسودة'
      : s === 'SUBMITTED'
        ? 'مقدمة للاستلام'
        : s === 'CONFIRMED'
          ? 'مستلمة'
          : s;
  }
  total() {
    return (
      this.lines()
        .filter((l) => l.selected)
        .reduce((sum, l) => sum + (moneyCents(l.amount) ?? 0), 0) / 100
    );
  }
  remove(key: string) {
    if (!this.busy() && !this.pending())
      this.lines.update((lines) => lines.filter((l) => l.key !== key));
  }
  clearLines() {
    if (!this.busy() && !this.pending()) this.lines.set([]);
  }
  addShipment() {
    void this.addShipments([this.tracking.trim()]);
  }
  async addShipments(numbers: string[]) {
    if (this.busy() || this.pending() || !this.auth.has('OPS_CASH_HANDOVERS_CREATE')) return;
    if (!this.auth.has('OPS_SHIPMENTS_READ')) {
      this.error.set('قراءة الشحنات مطلوبة لإضافة التحصيلات.');
      return;
    }
    const tracks = [...new Set(numbers.map((n) => n.trim()).filter(Boolean))];
    if (!tracks.length || tracks.length > 100) {
      this.error.set('اختَر من شحنة واحدة إلى ١٠٠ شحنة.');
      return;
    }
    this.busy.set(true);
    this.error.set('');
    this.message.set('');
    this.readResults.set([]);
    for (const tracking of tracks) {
      if (!this.auth.signedIn()) break;
      try {
        const row = await firstValueFrom(this.ops.find(tracking));
        const data = await firstValueFrom(
          forkJoin({
            row: of(row),
            balance: this.auth.has('OPS_COLLECTIONS_READ')
              ? this.api.balance(row.shipment.id)
              : of(null),
            charge:
              this.auth.has('OPS_SHIPPING_FEES_READ') && this.auth.has('OPS_ASSIGNMENTS_READ')
                ? this.api.charge(row.shipment.id)
                : of(null),
            assignments: this.auth.has('OPS_ASSIGNMENTS_READ')
              ? this.delivery.assignments(row.shipment.id)
              : of([] as Assignment[]),
          }),
        );
        const added: CashLine[] = [];
        const ship = data.row.shipment;
        for (const c of data.balance?.collections ?? []) {
          const holder = c.courierId ?? c.agentId;
          if (c.availableAmount > 0 && holder && ['COURIER', 'AGENT'].includes(c.holderType))
            added.push({
              key: 'GOODS-' + c.id,
              kind: 'GOODS',
              id: c.id,
              tracking: ship.trackingNo,
              branchId: ship.branchId,
              holderType: c.holderType as 'COURIER' | 'AGENT',
              holderId: holder,
              available: c.availableAmount,
              amount: c.availableAmount.toFixed(2),
              selected: true,
            });
        }
        const a = data.assignments
          .slice()
          .reverse()
          .find((a) => a.status === 'CONFIRMED');
        const holder = a?.courierId ?? a?.agentId;
        if (a && holder && data.charge?.holderType === a.assigneeType)
          for (const c of data.charge.collections) {
            if (c.availableAmount > 0)
              added.push({
                key: 'FEE-' + c.id,
                kind: 'FEE',
                id: c.id,
                tracking: ship.trackingNo,
                branchId: ship.branchId,
                holderType: a.assigneeType,
                holderId: holder,
                available: c.availableAmount,
                amount: c.availableAmount.toFixed(2),
                selected: true,
              });
          }
        const fresh = added.filter((l) => !this.lines().some((old) => old.key === l.key));
        this.lines.update((lines) => [...lines, ...fresh]);
        this.readResults.update((items) => [
          ...items,
          {
            tracking,
            note: fresh.length
              ? 'أُضيفت ' + fresh.length + ' بنود متاحة.'
              : 'لا توجد مبالغ جديدة متاحة، أو البنود مضافة بالفعل.',
          },
        ]);
      } catch (error) {
        this.readResults.update((items) => [...items, { tracking, note: cashError(error) }]);
      }
    }
    this.busy.set(false);
    this.tracking = '';
  }
  create() {
    if (this.busy() || this.pending() || !this.auth.has('OPS_CASH_HANDOVERS_CREATE')) return;
    const error = lineValidation(this.lines());
    if (error) {
      this.error.set(error);
      return;
    }
    const lines = this.lines().filter((l) => l.selected),
      first = lines[0];
    this.pending.set({
      requestId: crypto.randomUUID(),
      branchId: first.branchId,
      holderType: first.holderType,
      holderId: first.holderId,
      lines: lines
        .filter((l) => l.kind === 'GOODS')
        .map((l) => ({ collectionId: l.id, amount: moneyCents(l.amount)! / 100 })),
      shippingFeeLines: lines
        .filter((l) => l.kind === 'FEE')
        .map((l) => ({ shippingFeeCollectionId: l.id, amount: moneyCents(l.amount)! / 100 })),
    });
    this.retryCreate();
  }
  retryCreate() {
    const p = this.pending();
    if (!p || this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    this.message.set('');
    this.api
      .create(p)
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: (data) => {
          this.pending.set(null);
          this.lines.set([]);
          this.apply(data);
          this.busy.set(false);
          this.message.set('تم إنشاء مسودة العهدة وحجز مبالغها.');
          this.loadList();
        },
        error: (e) => {
          this.busy.set(false);
          if (!uncertain(e)) this.pending.set(null);
          this.error.set(cashError(e));
        },
      });
  }
  private apply(data: { details: HandoverDetails; etag: string }) {
    this.selected.set(data);
    this.blocked.set(false);
    this.received = '';
  }
  open(id: number) {
    if (this.busy() || this.pending() || !this.auth.has('OPS_CASH_HANDOVERS_READ')) return;
    this.busy.set(true);
    this.error.set('');
    this.message.set('');
    this.selected.set(null);
    this.api
      .detail(id)
      .pipe(takeUntilDestroyed(this.destroy))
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
  transition(action: 'submit' | 'confirm') {
    const s = this.selected();
    if (
      !s ||
      this.busy() ||
      this.blocked() ||
      this.pending() ||
      !this.auth.has(
        action === 'submit' ? 'OPS_CASH_HANDOVERS_SUBMIT' : 'OPS_CASH_HANDOVERS_CONFIRM',
      )
    )
      return;
    if (s.details.handover.status !== (action === 'submit' ? 'DRAFT' : 'SUBMITTED')) return;
    const cents = moneyCents(this.received);
    if (
      action === 'confirm' &&
      (cents === null || cents !== Math.round(s.details.handover.expectedAmount * 100))
    ) {
      this.error.set('المبلغ المستلم يجب أن يطابق المبلغ المتوقع بالكامل.');
      return;
    }
    this.busy.set(true);
    this.error.set('');
    this.message.set('');
    this.api
      .transition(
        s.details.handover.id,
        s.etag,
        action,
        action === 'confirm' ? cents! / 100 : undefined,
      )
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: (data) => {
          this.apply(data);
          this.busy.set(false);
          this.message.set(
            action === 'submit' ? 'تم تقديم العهدة للاستلام.' : 'تم تأكيد استلام العهدة النقدية.',
          );
          this.loadList();
        },
        error: (e) => {
          this.busy.set(false);
          this.blocked.set(true);
          this.error.set(cashError(e) + ' حدّث العهدة قبل أي إجراء جديد.');
        },
      });
  }
  loadList() {
    if (!this.auth.has('OPS_CASH_HANDOVERS_READ') || this.loadingList()) return;
    this.loadingList.set(true);
    this.listError.set('');
    this.api
      .list(this.page(), this.status)
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: (p) => {
          this.handovers.set(p.items);
          this.count.set(p.totalCount);
          this.loadingList.set(false);
        },
        error: (e) => {
          this.handovers.set([]);
          this.loadingList.set(false);
          this.listError.set(cashError(e));
        },
      });
  }
  navigate(delta: number) {
    if (this.loadingList() || this.page() + delta < 1) return;
    this.page.update((p) => p + delta);
    this.loadList();
  }
}


