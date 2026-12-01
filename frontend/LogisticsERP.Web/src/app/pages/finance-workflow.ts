import { ActionExcelPanel } from '../shared/action-excel';
import { Component, HostListener, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { DecimalPipe, DatePipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Auth } from '../core/auth';
import {
  Account,
  FinanceApi,
  FinanceKind,
  FinanceRecord,
  VersionedFinance,
  financeEligible,
  financeError,
  paymentAvailable,
  paymentLines,
  uncertainFinance,
} from '../core/finance';
import { Operations } from '../core/operations';
import { Shipment } from '../core/models';
import { ShipmentPicker } from '../shared/shipment-picker';
import { firstValueFrom } from 'rxjs';
interface Entry {
  value: VersionedFinance;
  selected: boolean;
  amount: string;
  message: string;
  needsRead?: boolean;
}
interface Pending {
  kind: FinanceKind;
  body: object;
  label: string;
}
const labels: Record<string, string> = {
  DRAFT: 'مسودة',
  APPROVED: 'معتمدة',
  PARTIALLY_PAID: 'مدفوعة جزئيًا',
  PAID: 'مدفوعة',
  CLOSED: 'ملغاة',
  CONFIRMED: 'دفع مؤكد',
  CANCELLED: 'ملغاة',
  REVERSED: 'دفع معكوس',
};
@Component({
  imports: [FormsModule, DecimalPipe, DatePipe, RouterLink, ShipmentPicker, ActionExcelPanel],
  template: `
    <div class="page-heading">
      <div>
        <span class="eyebrow">حسابات التاجر والمندوب والوكيل</span>
        <h1>{{ kind === 'settlements' ? 'التسويات' : 'المدفوعات' }}</h1>
        <p class="muted">راجع المستحق والحجوزات والتفاصيل قبل الاعتماد أو تأكيد الدفع.</p>
      </div>
      <a
        class="button secondary"
        [routerLink]="kind === 'settlements' ? '/payments' : '/settlements'"
        >{{ kind === 'settlements' ? 'المدفوعات' : 'التسويات' }}</a
      >
    </div>
    <app-action-excel [family]="kind" [disabled]="!canLeave()" (busyChange)="busy.set($event)" (executed)="loadRecords()" />
    @if (error()) {
      <p class="notice danger" role="alert">{{ error() }}</p>
    }
    @if (message()) {
      <p class="notice success" role="status">{{ message() }}</p>
    }
    @if (pending().length) {
      <p class="notice warning">
        في طلبات مالية نتيجتها غير مؤكدة. المبلغ والاختيارات محفوظة حتى التحقق بنفس الطلب.
      </p>
      <button class="button" (click)="resolve()" [disabled]="busy()">
        التحقق من الطلبات غير المؤكدة
      </button>
    }
    <section class="panel detail-card">
      <h2>الطرف والحساب المالي</h2>
      <div class="operation-form-grid">
        <div>
          <label for="financeParty">نوع الطرف</label
          ><select
            id="financeParty"
            [(ngModel)]="party"
            (ngModelChange)="partyChanged()"
            [disabled]="locked()"
          >
            <option value="MERCHANT">تاجر</option>
            <option value="COURIER">مندوب</option>
            <option value="AGENT">وكيل</option>
          </select>
        </div>
        <div>
          <label for="financeAccount">الحساب</label
          ><select
            id="financeAccount"
            [(ngModel)]="accountId"
            (ngModelChange)="loadAccount()"
            [disabled]="locked()"
          >
            <option [ngValue]="0">اختر الحساب</option>
            @for (a of filteredAccounts(); track a.id) {
              <option [ngValue]="a.id">{{ accountLabel(a) }}</option>
            }
          </select>
        </div>
      </div>
      @if (account(); as a) {
        <p>
          رصيد الدفتر: <strong>{{ a.balance | number: '1.2-2' }} ج.م</strong> ·
          {{ a.isActive && a.status === 'OPEN' ? 'حساب نشط' : 'الحساب غير متاح للإنشاء' }}
        </p>
        <p class="muted">
          الرصيد الدفتري يختلف عن المستحق المتاح للتسوية بعد تأكيد العهدة والحجوزات.
        </p>
      }
      <button class="button secondary" (click)="loadAccount()" [disabled]="locked() || !accountId">
        تحديث الحساب والسجلات
      </button>
    </section>
    @if (kind === 'settlements' && auth.has('FIN_SETTLEMENTS_CREATE')) {
      <section class="panel detail-card">
        <h2>إنشاء تسويات الشحنات المختارة</h2>
        <p class="muted">
          تسوية مستقلة لكل شحنة مؤهلة. خصومات التاجر القديمة ورسوم المرتجعات تُرحّل حسب قواعد الحساب
          حتى لو تخص شحنة أخرى. السجل يعرض الإجمالي والخصومات والصافي الفعلي.
        </p>
        <div class="operation-form-grid">
          <div>
            <label for="periodFrom">من تاريخ</label
            ><input id="periodFrom" type="date" [(ngModel)]="periodFrom" [disabled]="locked()" />
          </div>
          <div>
            <label for="periodTo">إلى تاريخ</label
            ><input id="periodTo" type="date" [(ngModel)]="periodTo" [disabled]="locked()" />
          </div>
        </div>
      </section>
      @if (auth.has('OPS_SHIPMENTS_READ') && !recordFilterOpen()) {
        <app-shipment-picker
          [assignmentFilters]="true"
          [branchFilter]="true"
          [disabled]="locked()"
          (add)="addShipments($event)"
          (scopeChange)="clearShips()"
        />
      } @else if (!auth.has('OPS_SHIPMENTS_READ')) {
        <p class="notice warning">اختيار الشحنات يتطلب صلاحية قراءة الشحنات.</p>
      }
      <section class="panel detail-card">
        <h2>الشحنات المختارة للتسوية</h2>
        <div class="table-wrap">
          <table>
            <thead>
              <tr>
                <th>اختيار</th>
                <th>الشحنة</th>
                <th>المستحق المؤهل</th>
                <th>النتيجة</th>
              </tr>
            </thead>
            <tbody>
              @for (s of ships(); track s.shipment.id) {
                <tr>
                  <td>
                    <input
                      type="checkbox"
                      [(ngModel)]="s.selected"
                      [disabled]="locked()"
                      [attr.aria-label]="'تسوية ' + s.shipment.trackingNo"
                    />
                  </td>
                  <td>
                    <bdi>{{ s.shipment.trackingNo }}</bdi>
                  </td>
                  <td>{{ eligibleAmount(s.shipment.id) | number: '1.2-2' }} ج.م</td>
                  <td>{{ s.message }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
        <button
          class="button"
          (click)="createSettlements()"
          [disabled]="locked() || !accountId || !selectedShips()"
        >
          إنشاء تسويات المختار
        </button>
      </section>
    }
    @if (auth.has('OPS_SHIPMENTS_READ') && auth.has('FIN_SETTLEMENTS_READ')) {
      <section class="panel detail-card">
        <button
          class="button secondary"
          (click)="recordFilterOpen.set(!recordFilterOpen())"
          [disabled]="locked()"
        >
          فلترة السجل بالشحنات
        </button>
        @if (recordShipIds().length) {
          <p>السجل مفلتر حسب {{ recordShipIds().length }} شحنة مختارة.</p>
          <button class="text-link" (click)="clearRecordFilter()" [disabled]="locked()">
            عرض كل سجلات الحساب
          </button>
        }
      </section>
      @if (recordFilterOpen()) {
        <app-shipment-picker
          heading="شحنات فلترة السجل"
          [assignmentFilters]="true"
          [branchFilter]="true"
          [disabled]="locked()"
          (add)="filterRecords($event)"
          (scopeChange)="clearRecordFilter()"
        />
      }
    }
    <section class="panel detail-card">
      <h2>{{ kind === 'settlements' ? 'سجل التسويات' : 'سجل المدفوعات' }}</h2>
      <label for="financeStatus">حالة السجل</label
      ><select id="financeStatus" [(ngModel)]="statusFilter" [disabled]="locked()">
        <option value="">كل الحالات</option>
        @for (s of statuses(); track s) {
          <option [value]="s">{{ label(s) }}</option>
        }
      </select>
      <p class="muted">
        اختيار تسوية أو أكثر لتخصيص دفع لنفس الحساب. تغيير الفلاتر لا يغير المبالغ التي سبق تأكيدها.
      </p>
      <button
        class="multi-select-trigger"
        (click)="dropdown.set(!dropdown())"
        [disabled]="locked()"
      >
        اختيار {{ kind === 'settlements' ? 'التسويات' : 'المدفوعات' }} ·
        {{ selectedEntries().length }} محددة
      </button>
      @if (dropdown()) {
        <div class="multi-select-menu">
          @for (e of visibleEntries(); track e.value.record.id) {
            <label class="multi-select-option"
              ><input
                type="checkbox"
                [(ngModel)]="e.selected"
                [disabled]="locked()"
                [attr.aria-label]="'اختيار سجل ' + e.value.record.id"
              /><bdi>{{ e.value.record.number }}</bdi> · {{ label(e.value.record.status) }}</label
            >
          }
        </div>
      }
      <div class="table-wrap">
        <table>
          <thead>
            <tr>
              <th>اختيار</th>
              <th>الرقم</th>
              <th>الحالة</th>
              <th>
                {{ kind === 'settlements' ? 'الإجمالي / الخصم / الصافي' : 'المبلغ / الطريقة' }}
              </th>
              <th>المتاح للدفع</th>
              <th>مبلغ الدفع</th>
              <th>النتيجة</th>
              <th>التفاصيل</th>
            </tr>
          </thead>
          <tbody>
            @for (e of visibleEntries(); track e.value.record.id) {
              <tr>
                <td>
                  <input
                    type="checkbox"
                    [(ngModel)]="e.selected"
                    [disabled]="locked()"
                    [attr.aria-label]="'معالجة سجل ' + e.value.record.id"
                  />
                </td>
                <td>
                  <bdi>{{ e.value.record.number }}</bdi>
                </td>
                <td>{{ label(e.value.record.status) }}</td>
                <td>
                  @if (kind === 'settlements') {
                    {{ e.value.record.grossAmount | number: '1.2-2' }} /
                    {{ e.value.record.shippingFeeDeduction | number: '1.2-2' }} /
                    {{ e.value.record.netAmount | number: '1.2-2' }}
                  } @else {
                    {{ e.value.record.amount | number: '1.2-2' }} ·
                    {{ e.value.record.method === 'CASH' ? 'نقدي' : 'تحويل بنكي' }}
                  }
                </td>
                <td>
                  @if (kind === 'settlements') {
                    {{ available(e.value.record) / 100 | number: '1.2-2' }}
                  }
                </td>
                <td>
                  @if (kind === 'settlements' && auth.has('FIN_PAYMENTS_CREATE')) {
                    <input
                      type="text"
                      inputmode="decimal"
                      [(ngModel)]="e.amount"
                      [disabled]="locked() || !payable(e.value.record)"
                      [attr.aria-label]="'مبلغ دفع ' + e.value.record.id"
                    />
                  }
                </td>
                <td>{{ e.message }}</td>
                <td>
                  <button
                    class="text-link"
                    (click)="detail.set(e.value.record)"
                    [disabled]="busy()"
                  >
                    التفاصيل</button
                  ><button class="text-link" (click)="refreshEntry(e)" [disabled]="locked()">
                    تحديث
                  </button>
                </td>
              </tr>
            }
          </tbody>
        </table>
      </div>
      <div class="operation-form-grid">
        <div>
          <label for="financeAction">الإجراء المالي</label
          ><select id="financeAction" [(ngModel)]="action" [disabled]="locked()">
            @for (a of actions(); track a) {
              <option [value]="a">{{ actionLabel(a) }}</option>
            }
          </select>
        </div>
        <div>
          <label for="financeReason">سبب أو إثبات الإجراء</label
          ><input id="financeReason" [(ngModel)]="reason" maxlength="200" [disabled]="locked()" />
        </div>
      </div>
      <button
        class="button secondary"
        (click)="transition()"
        [disabled]="locked() || !selectedEntries().length || !reason.trim() || !action"
      >
        تنفيذ الإجراء على المختار
      </button>
    </section>
    @if (kind === 'settlements' && auth.has('FIN_PAYMENTS_CREATE')) {
      <section class="panel detail-card">
        <h2>دفع جزئي أو كامل للتسويات المختارة</h2>
        <button
          class="button secondary"
          (click)="fillAvailable()"
          [disabled]="locked() || !selectedEntries().length"
        >
          ملء مبالغ المختار بالمتاح بالكامل
        </button>
        <p>
          إجمالي مبالغ الدفع الصحيحة المختارة:
          <strong>{{ paymentTotal() | number: '1.2-2' }} ج.م</strong>
        </p>
        <p class="muted">
          إنشاء مسودة يحجز المبلغ. الصرف الفعلي يُسجّل عند تأكيدها من شاشة المدفوعات. أي بند غير
          صالح يظهر للمراجعة، وتُجمع البنود الصالحة فقط لنفس الحساب.
        </p>
        <div class="operation-form-grid">
          <div>
            <label for="paymentMethod">طريقة الدفع</label
            ><select id="paymentMethod" [(ngModel)]="method" [disabled]="locked()">
              <option value="CASH">نقدي</option>
              <option value="BANK_TRANSFER">تحويل بنكي</option>
            </select>
          </div>
          <div>
            <label for="paymentReference">مرجع الدفع</label
            ><input
              id="paymentReference"
              [(ngModel)]="reference"
              maxlength="100"
              [disabled]="locked()"
            />
          </div>
        </div>
        <button
          class="button"
          (click)="createPayment()"
          [disabled]="locked() || !selectedEntries().length || !reference.trim()"
        >
          إنشاء مسودة دفع للمختار
        </button>
      </section>
    }
    @if (detail(); as r) {
      <section class="panel detail-card">
        <h2>تفاصيل {{ r.number }}</h2>
        <p>
          {{ label(r.status) }}
          @if (r.reference) {
            · مرجع: <bdi>{{ r.reference }}</bdi>
          }
          @if (r.reversalPaymentId) {
            · قيد عكس رقم {{ r.reversalPaymentId }}
          }
        </p>
        @if (kind === 'settlements') {
          <p>
            مدفوع: {{ r.paidAmount | number: '1.2-2' }} · متبقٍ:
            {{ r.unpaidAmount | number: '1.2-2' }} · محجوز لمسودات الدفع:
            {{ r.reservedPaymentAmount | number: '1.2-2' }}
          </p>
        }
        <div class="table-wrap">
          <table>
            <thead>
              <tr>
                <th>الشحنة / التسوية</th>
                <th>البند</th>
                <th>المبلغ</th>
              </tr>
            </thead>
            <tbody>
              @for (l of r.lines; track $index) {
                <tr>
                  <td>{{ l.shipmentId || l.settlementId }}</td>
                  <td>{{ l.type || 'تخصيص دفع' }}</td>
                  <td>{{ l.amount | number: '1.2-2' }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
        <h3>سجل الإجراءات</h3>
        @for (h of r.history; track $index) {
          <p>
            {{ label(h.status) }} · {{ utc(h.occurredAt) | date: 'dd/MM/yyyy HH:mm' }} ·
            {{ h.reason || h.evidence }}
          </p>
        }
      </section>
    }
  `,
})
export class FinanceWorkflow {
  auth = inject(Auth);
  api = inject(FinanceApi);
  ops = inject(Operations);
  route = inject(ActivatedRoute);
  kind = this.route.snapshot.data['kind'] as FinanceKind;
  party = 'MERCHANT';
  accountId = 0;
  periodFrom = new Date().toISOString().slice(0, 10);
  periodTo = this.periodFrom;
  method = 'CASH';
  reference = '';
  reason = '';
  action = '';
  statusFilter = '';
  accounts = signal<Account[]>([]);
  account = signal<Account | null>(null);
  entries = signal<Entry[]>([]);
  ships = signal<{ shipment: Shipment; selected: boolean; message: string }[]>([]);
  detail = signal<FinanceRecord | null>(null);
  busy = signal(false);
  error = signal('');
  message = signal('');
  pending = signal<Pending[]>([]);
  dropdown = signal(false);
  names = new Map<string, string>();
  label = (s: string) => labels[s] || s;
  utc = (s: string) => (/[zZ]$|[+-]\d\d:\d\d$/.test(s) ? s : s + 'Z');
  available = paymentAvailable;
  constructor() {
    void this.init();
  }
  @HostListener('window:beforeunload', ['$event']) unload(e: BeforeUnloadEvent) {
    if (!this.canLeave()) {
      e.preventDefault();
      e.returnValue = '';
    }
  }
  canLeave() {
    return !this.busy() && !this.pending().length;
  }
  locked() {
    return !this.canLeave();
  }
  filteredAccounts() {
    return this.accounts().filter((a) => a.partyType === this.party);
  }
  accountLabel(a: Account) {
    const id = a.merchantId || a.courierId || a.agentId;
    return (this.names.get(a.partyType + ':' + id) || 'طرف رقم ' + id) + ' · حساب ' + a.id;
  }
  actions() {
    return (
      this.kind === 'settlements' ? ['approve', 'cancel'] : ['confirm', 'cancel', 'reverse']
    ).filter((a) => this.auth.has('FIN_' + this.kind.toUpperCase() + '_' + a.toUpperCase()));
  }
  actionLabel(a: string) {
    return (
      (
        {
          approve: 'اعتماد التسوية',
          cancel: 'إلغاء',
          confirm: 'تأكيد الدفع',
          reverse: 'عكس دفع مؤكد',
        } as Record<string, string>
      )[a] || a
    );
  }
  visibleEntries() {
    return this.entries().filter(
      (e) =>
        (!this.statusFilter || e.value.record.status === this.statusFilter) &&
        (!this.recordShipIds().length ||
          this.recordShipments
            .get(e.value.record.id)
            ?.some((id) => this.recordShipIds().includes(id))),
    );
  }
  recordFilterOpen = signal(false);
  recordShipIds = signal<number[]>([]);
  recordShipments = new Map<number, number[]>();
  clearRecordFilter() {
    if (!this.locked()) {
      this.recordShipIds.set([]);
      this.entries().forEach((e) => (e.selected = false));
    }
  }
  async filterRecords(numbers: string[]) {
    if (this.locked()) return;
    this.busy.set(true);
    this.error.set('');
    try {
      const ids: number[] = [];
      for (const n of numbers) {
        const v = await firstValueFrom(this.ops.find(n));
        ids.push(v.shipment.id);
      }
      this.recordShipIds.set([...new Set(ids)]);
      this.entries().forEach((e) => (e.selected = false));
      this.recordFilterOpen.set(false);
    } catch (e) {
      this.error.set(financeError(e));
    } finally {
      this.busy.set(false);
    }
  }
  statuses() {
    return [...new Set(this.entries().map((e) => e.value.record.status))];
  }
  selectedEntries() {
    return this.visibleEntries().filter((e) => e.selected);
  }
  selectedShips() {
    return this.ships().filter((s) => s.selected).length;
  }
  payable(r: FinanceRecord) {
    return ['APPROVED', 'PARTIALLY_PAID'].includes(r.status) && paymentAvailable(r) > 0;
  }
  fillAvailable() {
    if (!this.locked()) {
      this.selectedEntries()
        .filter((e) => this.payable(e.value.record) && !e.needsRead)
        .forEach((e) => (e.amount = (paymentAvailable(e.value.record) / 100).toFixed(2)));
      this.entries.update((v) => [...v]);
    }
  }
  paymentTotal() {
    return (
      this.selectedEntries().reduce((n, e) => {
        try {
          const l = paymentLines([{ record: e.value.record, amount: e.amount }], this.accountId);
          return n + Math.round(l[0].amount * 100);
        } catch {
          return n;
        }
      }, 0) / 100
    );
  }
  async init() {
    this.busy.set(true);
    try {
      if (!this.auth.has('FIN_ACCOUNTS_READ'))
        throw new Error('قراءة الحسابات المالية مطلوبة لاختيار الطرف.');
      this.accounts.set(await this.api.all<Account>('accounts'));
      for (const [type, path, permission] of [
        ['MERCHANT', 'merchants', 'PARTY_MERCHANTS_READ'],
        ['COURIER', 'couriers', 'PARTY_COURIERS_READ'],
        ['AGENT', 'agents', 'PARTY_AGENTS_READ'],
      ]) {
        if (this.auth.has(permission)) {
          const v = await firstValueFrom(
            this.ops.all<{ id: number; name: string }>('/api/v1/parties/' + path),
          );
          v.forEach((p) => this.names.set(type + ':' + p.id, p.name));
        }
      }
      this.action = this.actions()[0] || '';
    } catch (e) {
      this.error.set(financeError(e));
    } finally {
      this.busy.set(false);
    }
  }
  partyChanged() {
    this.recordShipIds.set([]);
    this.accountId = 0;
    this.account.set(null);
    this.entries.set([]);
    this.ships.set([]);
    this.detail.set(null);
  }
  clearShips() {
    if (!this.locked()) this.ships.set([]);
  }
  async loadAccount() {
    if (this.locked()) return;
    this.busy.set(true);
    this.error.set('');
    try {
      this.account.set(this.accountId ? await this.api.account(this.accountId) : null);
      await this.loadRecords();
      this.ships.set([]);
      this.detail.set(null);
    } catch (e) {
      this.error.set(financeError(e));
    } finally {
      this.busy.set(false);
    }
  }
  async loadRecords() {
    this.detail.set(null);
    if (!this.auth.has('FIN_' + this.kind.toUpperCase() + '_READ')) {
      this.entries.set([]);
      return;
    }
    const rows = (await this.api.all<FinanceRecord>(this.kind)).filter(
      (r) => r.accountId === this.accountId,
    );
    const old = new Map(this.entries().map((e) => [e.value.record.id, e]));
    const result: Entry[] = [];
    this.recordShipments.clear();
    for (const r of rows) {
      const v = await this.api.read(this.kind, r.id);
      let shipmentIds = (v.record.lines || [])
        .map((l) => l.shipmentId)
        .filter((id): id is number => !!id);
      if (this.kind === 'payments' && this.auth.has('FIN_SETTLEMENTS_READ')) {
        for (const line of v.record.lines || []) {
          if (line.settlementId) {
            const settlement = await this.api.read('settlements', line.settlementId);
            shipmentIds.push(
              ...(settlement.record.lines || [])
                .map((l) => l.shipmentId)
                .filter((id): id is number => !!id),
            );
          }
        }
      }
      this.recordShipments.set(r.id, [...new Set(shipmentIds)]);
      const o = old.get(r.id);
      result.push({
        value: v,
        selected: o?.selected ?? false,
        amount: o?.amount ?? '',
        message: o?.message ?? '',
      });
    }
    this.entries.set(result);
  }
  eligibleAmount(id: number) {
    return (this.account()?.availableSources || [])
      .filter(
        (s) =>
          s.shipmentId === id &&
          ['COD', 'HOLDER'].includes(s.sourceType) &&
          s.eligibleAt.slice(0, 10) >= this.periodFrom &&
          s.eligibleAt.slice(0, 10) <= this.periodTo,
      )
      .reduce((n, s) => n + s.availableAmount, 0);
  }
  async addShipments(numbers: string[]) {
    if (this.locked()) return;
    this.busy.set(true);
    this.error.set('');
    try {
      const result = [...this.ships()];
      for (const tracking of numbers) {
        if (result.length >= 100) break;
        try {
          const v = await firstValueFrom(this.ops.find(tracking));
          if (!result.some((s) => s.shipment.id === v.shipment.id))
            result.push({ shipment: v.shipment, selected: true, message: '' });
        } catch (e) {
          this.error.set(tracking + ': ' + financeError(e));
        }
      }
      this.ships.set(result);
    } finally {
      this.busy.set(false);
    }
  }
  async send(p: Pending) {
    try {
      const r = await this.api.create(p.kind, p.body);
      this.message.set(p.label + ' · تم إنشاء السجل ' + r.id);
      return r;
    } catch (e) {
      if (uncertainFinance(e)) this.pending.update((v) => [...v, p]);
      throw e;
    }
  }
  async createSettlements() {
    if (this.locked() || !this.auth.has('FIN_SETTLEMENTS_CREATE')) return;
    if (!this.periodFrom || !this.periodTo || this.periodFrom > this.periodTo) {
      this.error.set('راجع بداية ونهاية الفترة.');
      return;
    }
    this.busy.set(true);
    this.error.set('');
    this.message.set('');
    let ok = 0,
      bad = 0;
    try {
      this.account.set(await this.api.account(this.accountId));
      for (const s of this.ships().filter((s) => s.selected)) {
        if (this.eligibleAmount(s.shipment.id) <= 0) {
          s.message = 'لا يوجد مستحق مؤهل غير محجوز في الفترة لهذا الحساب.';
          bad++;
          continue;
        }
        const body = {
          accountId: this.accountId,
          periodFrom: this.periodFrom,
          periodTo: this.periodTo,
          requestId: crypto.randomUUID(),
          shipmentIds: [s.shipment.id],
        };
        try {
          const r = await this.send({ kind: 'settlements', body, label: s.shipment.trackingNo });
          s.message = 'تم إنشاء التسوية ' + r.id;
          s.selected = false;
          ok++;
        } catch (e) {
          s.message = financeError(e);
          bad++;
        }
      }
      this.ships.update((v) => [...v]);
      await this.loadRecords();
      this.account.set(await this.api.account(this.accountId));
      this.message.set(`انتهى إنشاء التسويات: ${ok} ناجحة، ${bad} تحتاج مراجعة.`);
    } catch (e) {
      this.error.set(financeError(e));
    } finally {
      this.busy.set(false);
    }
  }
  async createPayment() {
    if (this.locked() || !this.auth.has('FIN_PAYMENTS_CREATE')) return;
    this.busy.set(true);
    this.error.set('');
    this.message.set('');
    try {
      const valid: { record: FinanceRecord; amount: string }[] = [];
      for (const e of this.selectedEntries()) {
        try {
          if (e.needsRead) throw new Error('حدّث السجل أولًا.');
          paymentLines([{ record: e.value.record, amount: e.amount }], this.accountId);
          valid.push({ record: e.value.record, amount: e.amount });
          e.message = '';
        } catch (err) {
          e.message = financeError(err);
        }
      }
      this.entries.update((v) => [...v]);
      const lines = paymentLines(valid, this.accountId);
      if (!this.reference.trim() || this.reference.trim().length > 100)
        throw new Error('مرجع دفع صحيح مطلوب.');
      const body = {
        accountId: this.accountId,
        amount: lines.reduce((n, l) => n + Math.round(l.amount * 100), 0) / 100,
        method: this.method,
        reference: this.reference.trim(),
        requestId: crypto.randomUUID(),
        lines,
      };
      const r = await this.send({ kind: 'payments', body, label: 'مسودة الدفع' });
      for (const e of this.entries().filter((e) =>
        lines.some((l) => l.settlementId === e.value.record.id),
      )) {
        e.message = 'حُجز المبلغ في مسودة الدفع ' + r.id;
        e.selected = false;
      }
      await this.loadRecords();
    } catch (e) {
      this.error.set(financeError(e));
    } finally {
      this.busy.set(false);
    }
  }
  async resolve() {
    if (this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    const remain: Pending[] = [];
    let ok = 0;
    for (const p of this.pending()) {
      try {
        await this.api.create(p.kind, p.body);
        ok++;
      } catch (e) {
        remain.push(p);
        this.error.set(financeError(e));
      }
    }
    this.pending.set(remain);
    try {
      await this.loadRecords();
      this.account.set(await this.api.account(this.accountId));
      this.message.set(`التحقق المالي: ${ok} طلبات مؤكدة، ${remain.length} غير مؤكدة.`);
    } catch (e) {
      this.error.set(financeError(e));
    } finally {
      this.busy.set(false);
    }
  }
  async refreshEntry(e: Entry) {
    if (this.locked()) return;
    this.busy.set(true);
    try {
      e.value = await this.api.read(this.kind, e.value.record.id);
      e.needsRead = false;
      e.message = 'تم تحديث السجل؛ راجع حالته.';
      this.entries.update((v) => [...v]);
    } catch (err) {
      this.error.set(financeError(err));
    } finally {
      this.busy.set(false);
    }
  }
  async transition() {
    if (
      this.locked() ||
      !this.auth.has('FIN_' + this.kind.toUpperCase() + '_' + this.action.toUpperCase()) ||
      !this.reason.trim()
    )
      return;
    if (this.selectedEntries().length > 100) {
      this.error.set('اختر حتى ١٠٠ سجل في العملية.');
      return;
    }
    this.busy.set(true);
    this.error.set('');
    let ok = 0,
      bad = 0;
    for (const e of this.selectedEntries()) {
      if (e.needsRead || !financeEligible(this.kind, this.action, e.value.record)) {
        e.message = 'الحالة أو الحجز لا يسمح بالإجراء؛ حدّث وراجع السجل.';
        bad++;
        continue;
      }
      try {
        await this.api.transition(this.kind, e.value, this.action, this.reason.trim());
        e.needsRead = true;
        e.message = 'تم الإجراء؛ جارٍ تحديث التفاصيل.';
        e.value = await this.api.read(this.kind, e.value.record.id);
        e.needsRead = false;
        e.selected = false;
        if (this.detail()?.id === e.value.record.id) this.detail.set(e.value.record);
        e.message = 'تم ' + this.actionLabel(this.action);
        ok++;
      } catch (err) {
        e.needsRead = true;
        e.message = financeError(err);
        bad++;
      }
    }
    this.entries.update((v) => [...v]);
    this.message.set(
      `انتهى الإجراء المالي · ${this.actionLabel(this.action)}: ${ok} ناجحة، ${bad} تحتاج مراجعة.`,
    );
    this.busy.set(false);
  }
}

