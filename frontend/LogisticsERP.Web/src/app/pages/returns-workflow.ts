import { ActionExcelPanel } from '../shared/action-excel';
import { Component, DestroyRef, HostListener, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { HttpClient } from '@angular/common/http';
import { firstValueFrom, forkJoin, of, switchMap } from 'rxjs';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Auth } from '../core/auth';
import { Operations, Warehouse, VersionedShipment, Option } from '../core/operations';
import { Branch, statusLabel } from '../core/models';
import { Balance, CashApi, cashError, moneyCents, uncertain } from '../core/cash';
import {
  ReturnsApi,
  ReturnKind,
  ReturnAction,
  ReturnRecord,
  RefundBody,
  returnNames,
  actionNames,
  returnPermission,
  ordinaryActions,
  postActions,
  eligibleReturn,
} from '../core/returns';
import { ShipmentPicker } from '../shared/shipment-picker';
export interface ReturnEntry {
  tracking: string;
  row?: VersionedShipment;
  records: ReturnRecord[];
  shipmentHistory?: { toStatus: string; changedAt: string; notes: string | null }[];
  balance: Balance | null;
  selected: boolean;
  needsRead: boolean;
  outcome: string;
  note: string;
  refundAmount: string;
  reference: string;
  pending?: { row: VersionedShipment; returnId: number; body: RefundBody };
}
@Component({
  imports: [FormsModule, DatePipe, DecimalPipe, RouterLink, ShipmentPicker, ActionExcelPanel],
  template: `
    <div class="page-heading">
      <div>
        <span class="eyebrow">حركة البضاعة ورد مستحق العميل</span>
        <h1>المرتجعات</h1>
        <p class="muted">اختيار فردي أو جماعي، ونتيجة واضحة لكل شحنة.</p>
      </div>
      <a routerLink="/shipments" class="button secondary">الشحنات</a>
    </div>
    <section class="panel detail-card">
      <label for="returnKind">مسار المرتجع</label
      ><select
        id="returnKind"
        [(ngModel)]="kind"
        (ngModelChange)="kindChanged()"
        [disabled]="busy() || hasPending()"
      >
        <option value="normal">مرتجع قبل التسليم</option>
        <option value="post">مرتجع بعد التسليم</option>
      </select>
      <p class="muted">
        {{
          kind === 'normal'
            ? 'طلب ← مراجعة ← رجوع للفرع ← مخزن ← تاجر'
            : 'طلب ← مراجعة ← إسناد الالتقاط ← استلام من العميل ← مخزن ← تاجر ← رد البضاعة نقديًا'
        }}
      </p>
      <p class="notice">
        رسوم الشحن الأصلية ومستحق المندوب أو الوكيل يظلان مستحقين، بدون رسوم إضافية لالتقاط المرتجع.
        رد البضاعة لا يشمل رسوم الشحن.
      </p>
    </section>
    <app-action-excel family="returns" [disabled]="busy() || hasPending()" (busyChange)="busy.set($event)" />
    @if (error()) {
      <p class="notice danger" role="alert">{{ error() }}</p>
    }
    @if (message()) {
      <p class="notice success" role="status">{{ message() }}</p>
    }
    <app-shipment-picker
      [branchFilter]="true"
      [assignmentFilters]="true"
      [disabled]="busy() || hasPending()"
      (scopeChange)="scopeChanged()"
      (add)="add($event)"
    />
    <section class="panel detail-card shipment-panel">
      <h2>إجراء المرتجع</h2>
      <div class="operation-form-grid">
        <div>
          <label for="returnAction">الإجراء المطلوب</label
          ><select
            id="returnAction"
            [(ngModel)]="action"
            (ngModelChange)="actionChanged()"
            [disabled]="busy() || hasPending()"
          >
            @for (a of actions(); track a) {
              <option [value]="a">{{ actionNames[a] }}</option>
            }
          </select>
        </div>
        @if (action === 'REQUEST') {
          <div>
            <label for="returnReason">سبب المرتجع</label
            ><select id="returnReason" [(ngModel)]="reason" [disabled]="busy() || hasPending()">
              <option value="CUSTOMER_REFUSED">رفض العميل</option>
              <option value="CUSTOMER_REQUEST">طلب العميل</option>
              <option value="WRONG_ITEM">بضاعة غير مطابقة</option>
              <option value="DAMAGED">تلف البضاعة</option>
              <option value="OTHER">سبب آخر</option>
            </select>
          </div>
        }
        @if (action === 'RECEIVE') {
          <div>
            <label for="returnWarehouse">مخزن استلام المرتجعات</label
            ><select
              id="returnWarehouse"
              [(ngModel)]="warehouseId"
              [disabled]="busy() || hasPending() || loadingLookups()"
            >
              <option [ngValue]="0">اختر المخزن</option>
              @for (w of warehouses(); track w.warehouseId) {
                <option [ngValue]="w.warehouseId">{{ w.name }} · فرع {{ w.branchId }}</option>
              }
            </select>
          </div>
        }
        @if (action === 'COMPLETE') {
          <div>
            <label for="returnMerchant">التاجر المستلم للمرتجعات</label
            ><select
              id="returnMerchant"
              [(ngModel)]="merchantId"
              [disabled]="busy() || hasPending() || loadingLookups()"
            >
              <option [ngValue]="0">اختر التاجر</option>
              @for (m of merchants(); track m.id) {
                <option [ngValue]="m.id">{{ m.name }}</option>
              }
            </select>
          </div>
        }
        @if (action === 'ASSIGN') {
          <div>
            <label for="pickupType">طرف التقاط المرتجع</label
            ><select
              id="pickupType"
              [(ngModel)]="holderType"
              (ngModelChange)="holderId = 0; loadParties()"
              [disabled]="busy() || hasPending()"
            >
              <option value="COURIER">مندوب</option>
              <option value="AGENT">وكيل</option>
            </select>
          </div>
          <div>
            <label for="pickupHolder">المندوب أو الوكيل للالتقاط</label
            ><select
              id="pickupHolder"
              [(ngModel)]="holderId"
              [disabled]="busy() || hasPending() || loadingParties()"
            >
              <option [ngValue]="0">اختر الطرف</option>
              @for (p of parties(); track p.id) {
                <option [ngValue]="p.id">{{ p.name }}</option>
              }
            </select>
          </div>
        }
        @if (action === 'REFUND') {
          <div>
            <label for="refundMethod">طريقة رد قيمة البضاعة</label
            ><select id="refundMethod" [(ngModel)]="method" [disabled]="busy() || hasPending()">
              <option value="CASH">نقدي</option>
              <option value="BANK_TRANSFER">تحويل بنكي</option>
            </select>
          </div>
        }
        <div class="span-two">
          <label for="returnNotes"
            >تفاصيل الإجراء
            {{
              ['REQUEST', 'REJECT', 'CANCEL', 'CANCEL_PICKUP'].includes(action)
                ? '(مطلوبة)'
                : '(اختياري)'
            }}</label
          ><textarea
            id="returnNotes"
            rows="2"
            [value]="notes"
            (input)="notes = $any($event.target).value"
            maxlength="1000"
            [disabled]="busy() || hasPending()"
          ></textarea>
        </div>
      </div>
      <p class="muted">
        كل إجراء يُراجع حالة الشحنة وصلاحيته ونسختها. اختيار تاجر للتسليم يمنع تسليم شحنات تخص
        تاجرًا مختلفًا.
      </p>
    </section>
    <section class="panel shipment-panel">
      <div class="panel-heading">
        <h2>شحنات المرتجعات</h2>
        <span>{{ entries().length }} شحنة</span>
      </div>
      <div class="table-wrap">
        <table class="return-results">
          <thead>
            <tr>
              <th>
                <input
                  type="checkbox"
                  aria-label="اختيار جميع شحنات المرتجعات"
                  [checked]="allSelected()"
                  (change)="selectAll($any($event.target).checked)"
                  [disabled]="busy() || hasPending()"
                />
              </th>
              <th>رقم التتبع</th>
              <th>العميل / التاجر / الفرع</th>
              <th>حالة الشحنة</th>
              <th>حالة المرتجع</th>
              @if (kind === 'post') {
                <th>البضاعة المحصلة</th>
                <th>مبلغ الرد وتأكيده</th>
                <th>مرجع رد البضاعة</th>
              }
              <th>النتيجة</th>
              <th>الإجراءات</th>
            </tr>
          </thead>
          <tbody>
            @for (e of entries(); track e.tracking) {
              <tr>
                <td>
                  <input
                    type="checkbox"
                    [(ngModel)]="e.selected"
                    [attr.aria-label]="'معالجة مرتجع ' + e.tracking"
                    [disabled]="busy() || hasPending()"
                  />
                </td>
                <td>
                  <bdi>{{ e.tracking }}</bdi>
                </td>
                <td>
                  {{ e.row?.shipment?.customerName || '—' }} · تاجر
                  {{ e.row?.shipment?.merchantId }} · فرع {{ e.row?.shipment?.branchId }}
                </td>
                <td>{{ e.row ? label(e.row.shipment.status) : 'لم تُقرأ' }}</td>
                <td>{{ latest(e) ? state(latest(e)!.status) : 'لا يوجد طلب' }}</td>
                @if (kind === 'post') {
                  <td>{{ e.balance?.collectedAmount | number: '1.2-2' }} ج.م</td>
                  <td>
                    <input
                      class="cash-line-amount"
                      inputmode="decimal"
                      [(ngModel)]="e.refundAmount"
                      [attr.aria-label]="'مبلغ رد البضاعة ' + e.tracking"
                      [disabled]="
                        busy() ||
                        hasPending() ||
                        action !== 'REFUND' ||
                        !canRefund(e) ||
                        !auth.has('FIN_CUSTOMER_REFUNDS_CREATE')
                      "
                    />
                  </td>
                  <td>
                    <input
                      class="cash-line-amount"
                      [(ngModel)]="e.reference"
                      maxlength="100"
                      [attr.aria-label]="'مرجع رد البضاعة ' + e.tracking"
                      [disabled]="
                        busy() ||
                        hasPending() ||
                        action !== 'REFUND' ||
                        !canRefund(e) ||
                        !auth.has('FIN_CUSTOMER_REFUNDS_CREATE')
                      "
                    />
                  </td>
                }
                <td>
                  {{ e.outcome }}<span class="row-message">{{ e.note }}</span>
                </td>
                <td>
                  <button
                    class="text-link"
                    (click)="reread(e)"
                    [disabled]="busy() || hasPending()"
                    [attr.aria-label]="'تحديث المرتجع ' + e.tracking"
                  >
                    تحديث</button
                  ><button
                    class="text-link"
                    (click)="showDetails.set(showDetails() === e.tracking ? '' : e.tracking)"
                    [disabled]="busy()"
                  >
                    السجل</button
                  ><button
                    class="text-link"
                    (click)="remove(e)"
                    [disabled]="busy() || hasPending()"
                  >
                    إزالة
                  </button>
                </td>
              </tr>
            } @empty {
              <tr>
                <td colspan="10" class="table-empty">اختَر الشحنات أو أضف أرقام التتبع أولًا.</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
      <div class="operation-actions detail-card">
        <button
          class="button primary"
          (click)="execute()"
          [disabled]="busy() || hasPending() || !canExecute()"
        >
          تنفيذ إجراء المرتجعات
        </button>
        @if (hasPending()) {
          <button class="button secondary" (click)="resolveRefunds()" [disabled]="busy()">
            التحقق من رد المبالغ غير المؤكد
          </button>
        }
      </div>
    </section>
    @for (e of entries(); track e.tracking) {
      @if (showDetails() === e.tracking) {
        <section class="panel detail-card shipment-panel">
          <h2>
            سجل المرتجع · <bdi>{{ e.tracking }}</bdi>
          </h2>
          @for (r of e.records; track r.id) {
            <h3>طلب {{ r.id }} · {{ state(r.status) }}</h3>
            <p>
              {{ r.reasonCode }} · {{ r.notes }} · {{ r.requestedAt | date: 'dd/MM/yyyy HH:mm' }}
            </p>
            @for (p of r.pickups || []; track p.id) {
              <p>
                التقاط {{ p.id }} ·
                {{ p.courierId ? 'مندوب ' + p.courierId : 'وكيل ' + p.agentId }} ·
                {{ state(p.status) }} · {{ p.assignedAt | date: 'dd/MM/yyyy HH:mm' }}
              </p>
            }
            @for (h of r.history || []; track $index) {
              <p>
                {{ actionLabel(h.action) }} · {{ state(h.status) }} ·
                {{ h.occurredAt | date: 'dd/MM/yyyy HH:mm' }} · {{ h.notes }}
              </p>
            }
            @if (r.refund; as f) {
              <div class="notice success">
                <strong>تم رد {{ f.amount | number: '1.2-2' }} ج.م للبضاعة</strong>
                <p>
                  {{ f.method === 'CASH' ? 'نقدي' : 'تحويل بنكي' }} · {{ f.reference }} ·
                  {{ f.refundedAt | date: 'dd/MM/yyyy HH:mm' }}
                </p>
                <p>
                  خُصم من تسويات غير مدفوعة:
                  {{ f.deductedFromUnpaidSettlements | number: '1.2-2' }} ج.م · مديونية متبقية على
                  التاجر: {{ f.remainingRecovery | number: '1.2-2' }} ج.م
                </p>
              </div>
            }
          } @empty {
            <p class="muted">لا توجد طلبات مرتجع.</p>
          }
          <h3>حركة الشحنة</h3>
          @for (h of e.shipmentHistory || []; track $index) {
            <p>
              {{ label(h.toStatus) }} · {{ h.changedAt | date: 'dd/MM/yyyy HH:mm' }} · {{ h.notes }}
            </p>
          }
        </section>
      }
    }
  `,
})
export class ReturnsWorkflow {
  actionLabel(value: string) {
    return (actionNames as Record<string, string>)[value] ?? value;
  }
  auth = inject(Auth);
  private ops = inject(Operations);
  private api = inject(ReturnsApi);
  private cash = inject(CashApi);
  private http = inject(HttpClient);
  private destroy = inject(DestroyRef);
  private alive = true;
  private partyGeneration = 0;
  kind: ReturnKind = 'normal';
  action: ReturnAction = 'REQUEST';
  reason = 'CUSTOMER_REFUSED';
  private notesText = signal('');
  get notes() {
    return this.notesText();
  }
  set notes(value: string) {
    this.notesText.set(value);
  }
  warehouseId = 0;
  merchantId = 0;
  holderType: 'COURIER' | 'AGENT' = 'COURIER';
  holderId = 0;
  method: 'CASH' | 'BANK_TRANSFER' = 'CASH';
  entries = signal<ReturnEntry[]>([]);
  warehouses = signal<Warehouse[]>([]);
  merchants = signal<Option[]>([]);
  parties = signal<Option[]>([]);
  loadingLookups = signal(false);
  loadingParties = signal(false);
  busy = signal(false);
  error = signal('');
  message = signal('');
  showDetails = signal('');
  label = statusLabel;
  actionNames = actionNames;
  constructor() {
    this.destroy.onDestroy(() => (this.alive = false));
    const route = inject(ActivatedRoute).snapshot;
    this.kind = route.queryParamMap.get('kind') === 'post' ? 'post' : 'normal';
    this.actionChanged();
    this.loadLookups();
    const tracking = route.queryParamMap.get('tracking');
    if (tracking) void this.add([tracking]);
  }
  actions() {
    return (this.kind === 'normal' ? ordinaryActions : postActions).filter((a) =>
      this.auth.has(returnPermission(this.kind, a)),
    );
  }
  hasPending() {
    return this.entries().some((e) => !!e.pending);
  }
  @HostListener('window:beforeunload', ['$event']) unload(e: BeforeUnloadEvent) {
    if (this.busy() || this.hasPending()) e.preventDefault();
  }
  canLeave() {
    if (!this.auth.signedIn() || (!this.busy() && !this.hasPending())) return true;
    this.error.set('انتظر التنفيذ أو تحقق من رد المبالغ قبل مغادرة الشاشة.');
    return false;
  }
  state(s: string) {
    return returnNames[s] ?? s;
  }
  latest(e: ReturnEntry) {
    return e.records.at(-1);
  }
  canExecute() {
    return (
      this.auth.has(returnPermission(this.kind, this.action)) &&
      this.entries().some(
        (e) =>
          e.selected &&
          e.row &&
          !e.needsRead &&
          eligibleReturn(this.kind, this.action, e.row, this.latest(e)),
      )
    );
  }
  canRefund(e: ReturnEntry) {
    return !!e.row && !e.needsRead && eligibleReturn('post', 'REFUND', e.row, this.latest(e));
  }
  allSelected() {
    return this.entries().length > 0 && this.entries().every((e) => e.selected);
  }
  selectAll(value: boolean) {
    if (!this.busy() && !this.hasPending()) {
      this.entries().forEach((e) => (e.selected = value));
      this.touch();
    }
  }
  private touch() {
    if (this.alive) this.entries.set([...this.entries()]);
  }
  kindChanged() {
    if (this.busy() || this.hasPending()) return;
    this.entries.set([]);
    this.showDetails.set('');
    this.error.set('');
    this.message.set('');
    this.action = 'REQUEST';
    this.reason = this.kind === 'post' ? 'CUSTOMER_REQUEST' : 'CUSTOMER_REFUSED';
    this.actionChanged();
  }
  scopeChanged() {
    if (!this.busy() && !this.hasPending()) {
      this.entries.set([]);
      this.message.set('تغيرت الفلاتر؛ اختَر الشحنات المطابقة من جديد.');
    }
  }
  actionChanged() {
    const actions = this.actions();
    if (!actions.includes(this.action)) this.action = actions[0] ?? 'REQUEST';
    if (this.action === 'ASSIGN') this.loadParties();
    if (this.action === 'COMPLETE') {
      const ids = [
        ...new Set(
          this.entries()
            .filter((e) => e.selected && e.row)
            .map((e) => e.row!.shipment.merchantId),
        ),
      ];
      this.merchantId = ids.length === 1 ? ids[0] : 0;
    }
  }
  private loadLookups() {
    this.loadingLookups.set(true);
    forkJoin({
      merchants: this.ops.all<Option>('/api/v1/parties/merchants'),
      warehouses: this.ops.all<Warehouse>('/api/v1/core/warehouses?isActive=true'),
    })
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: (data) => {
          this.merchants.set(data.merchants);
          this.warehouses.set(data.warehouses);
          this.loadingLookups.set(false);
        },
        error: (e) => {
          this.loadingLookups.set(false);
          this.error.set(cashError(e));
        },
      });
  }
  loadParties() {
    const gen = ++this.partyGeneration;
    this.holderId = 0;
    this.loadingParties.set(true);
    this.ops
      .all<Option>(
        `/api/v1/parties/${this.holderType === 'COURIER' ? 'couriers' : 'agents'}?isActive=true`,
      )
      .pipe(takeUntilDestroyed(this.destroy))
      .subscribe({
        next: (p) => {
          if (gen === this.partyGeneration) {
            this.parties.set(p);
            this.loadingParties.set(false);
          }
        },
        error: (e) => {
          if (gen === this.partyGeneration) {
            this.loadingParties.set(false);
            this.error.set(cashError(e));
          }
        },
      });
  }
  private async read(e: ReturnEntry) {
    const permission = this.kind === 'normal' ? 'OPS_RETURNS_READ' : 'OPS_POST_RETURNS_READ';
    if (!this.auth.has(permission)) throw new Error('قراءة سجل المرتجعات مطلوبة لهذه الشاشة.');
    const row = await firstValueFrom(this.ops.find(e.tracking));
    const data = await firstValueFrom(
      forkJoin({
        records: this.api.read(this.kind, row.shipment.id),
        history: this.http.get<{ toStatus: string; changedAt: string; notes: string | null }[]>(
          '/api/v1/shipments/' + row.shipment.id + '/history',
        ),
        balance:
          this.kind === 'post' && this.auth.has('OPS_COLLECTIONS_READ')
            ? this.cash.balance(row.shipment.id)
            : of(null),
      }),
    );
    e.row = row;
    e.shipmentHistory = data.history;
    e.records = data.records;
    e.balance = data.balance;
    e.needsRead = false;
  }
  async add(numbers: string[]) {
    if (this.busy() || this.hasPending()) return;
    const fresh = [...new Set(numbers.map((n) => n.toUpperCase()))].filter(
      (t) => !this.entries().some((e) => e.tracking.toUpperCase() === t),
    );
    if (this.entries().length + fresh.length > 100) {
      this.error.set('الحد الأقصى ١٠٠ شحنة.');
      return;
    }
    this.busy.set(true);
    this.error.set('');
    for (const tracking of fresh) {
      if (!this.alive) break;
      const e: ReturnEntry = {
        tracking,
        records: [],
        balance: null,
        selected: true,
        needsRead: true,
        outcome: 'جارٍ القراءة',
        note: '',
        refundAmount: '',
        reference: '',
      };
      this.entries.update((rows) => [...rows, e]);
      try {
        await this.read(e);
        e.outcome = 'جاهزة للمراجعة';
      } catch (error) {
        e.note = error instanceof Error && !('status' in error) ? error.message : cashError(error);
        e.outcome = 'لم تُقرأ';
      }
      this.touch();
    }
    if (this.alive) this.busy.set(false);
  }
  remove(e: ReturnEntry) {
    if (!this.busy() && !this.hasPending())
      this.entries.update((rows) => rows.filter((r) => r !== e));
  }
  async reread(e: ReturnEntry) {
    if (this.busy() || this.hasPending()) return;
    this.busy.set(true);
    try {
      await this.read(e);
      e.outcome = 'تمت القراءة';
      e.note = 'راجع الحالة والمبالغ قبل إجراء جديد.';
    } catch (error) {
      e.needsRead = true;
      e.note = cashError(error);
    }
    this.touch();
    if (this.alive) this.busy.set(false);
  }
  private validate(e: ReturnEntry, action: ReturnAction) {
    if (!e.row || e.needsRead) throw new Error('أعد قراءة الشحنة وسجل المرتجع أولًا.');
    if (!this.auth.has(returnPermission(this.kind, action)))
      throw new Error('لا توجد صلاحية لتنفيذ الإجراء.');
    if (!eligibleReturn(this.kind, action, e.row, this.latest(e)))
      throw new Error('الشحنة أو المرتجع غير مؤهل لهذا الإجراء حاليًا.');
    const notes = this.notes.trim();
    if (
      notes.length > 1000 ||
      (['REQUEST', 'REJECT', 'CANCEL', 'CANCEL_PICKUP'].includes(action) && !notes)
    )
      throw new Error('تفاصيل الإجراء مطلوبة، بحد أقصى ١٠٠٠ حرف.');
    if (
      action === 'RECEIVE' &&
      (!this.warehouseId ||
        !this.warehouses().some(
          (w) => w.warehouseId === this.warehouseId && w.branchId === e.row!.shipment.branchId,
        ))
    )
      throw new Error('اختر مخزنًا نشطًا في فرع الشحنة.');
    if (
      action === 'COMPLETE' &&
      (!this.merchantId || e.row.shipment.merchantId !== this.merchantId)
    )
      throw new Error('الشحنة لا تخص التاجر المختار لاستلام المرتجع.');
    if (action === 'ASSIGN' && !this.holderId) throw new Error('اختَر المندوب أو الوكيل للالتقاط.');
  }
  async execute() {
    if (this.busy() || this.hasPending()) return;
    this.busy.set(true);
    this.error.set('');
    this.message.set('');
    const action = this.action;
    let accepted = 0,
      rejected = 0,
      skipped = 0;
    for (const e of this.entries().filter((e) => e.selected)) {
      if (!this.alive) break;
      let committed = false;
      try {
        if (
          action === 'REFUND' &&
          !e.needsRead &&
          this.latest(e)?.status === 'CLOSED' &&
          (this.latest(e)?.refund || e.balance?.collectedAmount === 0)
        ) {
          skipped++;
          e.outcome = this.latest(e)?.refund ? 'رد سابق مسجل' : 'مغلقة بدون رد';
          e.note = this.latest(e)?.refund
            ? 'قيمة البضاعة رُدّت بالفعل؛ لم يُكرر القيد.'
            : 'لا توجد قيمة بضاعة محصلة؛ أُغلق المرتجع دون رد وهمي.';
          this.touch();
          continue;
        }
        this.validate(e, action);
        const last = this.latest(e);
        if (action === 'REFUND') {
          const cents = moneyCents(e.refundAmount);
          if (
            cents === null ||
            !e.balance ||
            cents !== Math.round(e.balance.collectedAmount * 100) ||
            !e.reference.trim() ||
            e.reference.trim().length > 100
          )
            throw new Error('رد البضاعة يجب أن يساوي المحصل فعليًا، مع مرجع صالح حتى ١٠٠ حرف.');
          e.pending = {
            row: e.row!,
            returnId: last!.id,
            body: {
              amount: cents / 100,
              method: this.method,
              reference: e.reference.trim(),
              requestId: crypto.randomUUID(),
            },
          };
          await this.sendRefund(e);
          if (e.pending || e.needsRead) {
            rejected++;
            continue;
          }
          accepted++;
          continue;
        }
        const body =
          action === 'REQUEST'
            ? { reasonCode: this.reason, notes: this.notes.trim() }
            : {
                notes: this.notes.trim() || null,
                ...(action === 'RECEIVE' ? { warehouseId: this.warehouseId } : {}),
                ...(action === 'ASSIGN'
                  ? { holderType: this.holderType, holderId: this.holderId }
                  : {}),
              };
        await firstValueFrom(this.api.mutate(this.kind, e.row!, action, last?.id, body));
        committed = true;
        e.needsRead = true;
        e.outcome = 'تم الإجراء';
        e.note = actionNames[action];
        await this.read(e);
        accepted++;
      } catch (error) {
        rejected++;
        e.needsRead = true;
        e.outcome = committed
          ? 'تم؛ يلزم تحديث السجل'
          : error instanceof Error && !('status' in error)
            ? 'لم يُنفذ'
            : uncertain(error)
              ? 'نتيجة غير مؤكدة'
              : 'لم يُنفذ';
        e.note = committed
          ? 'نجح الإجراء لكن تعذر تحديث السجل. أعد القراءة قبل إجراء جديد.'
          : error instanceof Error && !('status' in error)
            ? error.message
            : cashError(error);
      }
      this.touch();
    }
    if (this.alive) {
      this.busy.set(false);
      this.message.set(
        `انتهى الإجراء · ${actionNames[action]}: ${accepted} شحنة ناجحة، ${rejected} شحنة تحتاج مراجعة، ${skipped} لا تحتاج ردًا جديدًا.`,
      );
    }
  }
  private async sendRefund(e: ReturnEntry) {
    const p = e.pending!;
    if (!this.alive) return;
    try {
      await firstValueFrom(this.api.mutate('post', p.row, 'REFUND', p.returnId, p.body));
      e.pending = undefined;
      e.needsRead = true;
      e.outcome = 'تم رد البضاعة';
      e.note = 'تم تسجيل رد المبلغ وخصمه من مستحق التاجر.';
      await this.read(e);
    } catch (error) {
      e.needsRead = true;
      if (e.pending && !uncertain(error)) e.pending = undefined;
      e.outcome = e.pending ? 'رد غير مؤكد' : 'تحتاج تحديثًا';
      e.note = cashError(error);
    }
    this.touch();
  }
  async resolveRefunds() {
    if (this.busy()) return;
    this.busy.set(true);
    this.message.set('');
    let resolved = 0;
    for (const e of this.entries().filter((e) => e.pending)) {
      if (!this.alive) break;
      await this.sendRefund(e);
      if (!e.pending && !e.needsRead) resolved++;
    }
    if (this.alive) {
      this.busy.set(false);
      this.message.set(
        `اكتمل التحقق من الرد المالي: ${resolved} شحنة ناجحة، ${this.entries().filter((e) => e.pending || e.needsRead).length} شحنة تحتاج مراجعة.`,
      );
    }
  }
}


