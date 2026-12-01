import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { HttpClient } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { Auth,errorMessage } from '../core/auth';
import { Operations } from '../core/operations';
import { Page } from '../core/models';

interface GeographyRow {
  governorateId: number;
  areaId?: number;
  code: string;
  nameEn: string;
  nameAr?: string;
  isActive: boolean;
}
@Component({
  imports: [FormsModule, RouterLink],
  styles: [` .panel { padding: 24px; } .operation-form-grid { align-items: end; } .operation-form-grid .button { align-self: end; min-height: 44px; } .operation-actions { margin-block: 16px; gap: 16px; } `],
  template: ` <div class="page-heading">
      <div>
        <p class="eyebrow">البيانات الأساسية</p>
        <h1>{{ areas ? 'المناطق' : 'المحافظات' }}</h1>
        <p>بيانات مشتركة بين الشركات للعرض والتنزيل فقط.</p>
      </div>
    </div>
    <div class="panel">
      <nav class="operation-actions">
        <a routerLink="/governorates">المحافظات</a><a routerLink="/areas">المناطق</a>
      </nav>
      <form class="operation-form-grid" (ngSubmit)="load(1)">
        <label
          >البحث<input
            name="search"
            [(ngModel)]="search"
            maxlength="200"
            placeholder="الكود أو الاسم"
        /></label>
        <label
          >الحالة<select aria-label="الحالة" name="active" [(ngModel)]="active">
            <option value="">الكل</option>
            <option value="true">نشط</option>
            <option value="false">غير نشط</option>
          </select></label
        >
        @if (areas) {
          <label
            >المحافظة<select aria-label="المحافظة" name="governorate" [(ngModel)]="governorate">
              <option value="">كل المحافظات</option>
              @for (item of governorates(); track item.governorateId) {
                <option [value]="item.governorateId">
                  {{ item.code }} — {{ item.nameAr || item.nameEn }}
                </option>
              }
            </select></label
          >
        }
        <button class="button primary" [disabled]="busy()">بحث</button>
        <button
          class="button"
          type="button"
          (click)="download()" [hidden]="!auth.has('CORE_GEOGRAPHY_EXPORT')"
          [disabled]="busy() || downloading()"
        >
          {{ downloading() ? 'جارٍ التنزيل…' : 'تنزيل Excel' }}
        </button>
      </form>
      @if (error()) {
        <p class="notice danger" role="alert">{{ error() }}</p>
      }
      <p aria-live="polite">{{ busy() ? 'جارٍ تحميل البيانات…' : 'عدد النتائج: ' + total() }}</p>
      <div class="table-wrap">
        <table>
          <thead>
            <tr>
              <th>الكود</th>
              <th>الاسم بالعربية</th>
              <th>الاسم بالإنجليزية</th>
              @if (areas) {
                <th>المحافظة</th>
              }
              <th>الحالة</th>
            </tr>
          </thead>
          <tbody>
            @for (row of rows(); track row.areaId ?? row.governorateId) {
              <tr>
                <td dir="ltr">{{ row.code }}</td>
                <td>{{ row.nameAr || '—' }}</td>
                <td>{{ row.nameEn }}</td>
                @if (areas) {
                  <td>{{ governorateName(row.governorateId) }}</td>
                }
                <td>{{ row.isActive ? 'نشط' : 'غير نشط' }}</td>
              </tr>
            }
            @if (!busy() && !rows().length) {
              <tr>
                <td [attr.colspan]="areas ? 5 : 4">لا توجد نتائج.</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
      <div class="operation-actions">
        <button class="button" [disabled]="busy() || page() === 1" (click)="load(page() - 1)">
          السابق</button
        ><span>الصفحة {{ page() }}</span
        ><button
          class="button"
          [disabled]="busy() || page() * 20 >= total()"
          (click)="load(page() + 1)"
        >
          التالي
        </button>
      </div>
      <p>
        ملف Excel يشمل كل النتائج المطابقة للبحث الحالي. تعديل البيانات المشتركة غير متاح في هذه
        المرحلة.
      </p>
    </div>`,
})
export class Geography {
 auth=inject(Auth);
  private http = inject(HttpClient);
  private operations = inject(Operations);
  private destroy = inject(DestroyRef);
  readonly areas = inject(ActivatedRoute).snapshot.data['kind'] === 'areas';
  rows = signal<GeographyRow[]>([]);
  governorates = signal<GeographyRow[]>([]);
  total = signal(0);
  page = signal(1);
  busy = signal(false);
  downloading = signal(false);
  error = signal('');
  search = '';
  active = '';
  governorate = '';
  private applied: Record<string, string> = {};
  constructor() {
    if (this.areas)
      this.operations
        .all<GeographyRow>('/api/v1/core/governorates')
        .pipe(takeUntilDestroyed(this.destroy))
        .subscribe({
          next: (rows) => this.governorates.set(rows),
          error: (e) => this.error.set(errorMessage(e)),
        });
    this.load(1);
  }
  governorateName(id: number) {
    const g = this.governorates().find((x) => x.governorateId === id);
    return g?.nameAr || g?.nameEn || String(id);
  }
  private filters() {
    const params: Record<string, string> = {};
    if (this.search.trim()) params['search'] = this.search.trim();
    if (this.active) params['isActive'] = this.active;
    if (this.areas && this.governorate) params['governorateId'] = this.governorate;
    return params;
  }
  load(page: number) {
    if (this.busy()) return;
    const filters = page === 1 ? this.filters() : this.applied;
    this.busy.set(true);
    this.error.set('');
    this.http
      .get<Page<GeographyRow>>('/api/v1/core/' + (this.areas ? 'areas' : 'governorates'), {
        params: { ...filters, page, pageSize: 20 },
      })
      .pipe(
        takeUntilDestroyed(this.destroy),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: (result) => {
          this.rows.set(result.items);
          this.page.set(result.page);
          this.total.set(result.totalCount);
          this.applied = filters;
        },
        error: (e) => this.error.set(errorMessage(e)),
      });
  }
  download() {
    if (!this.auth.has('CORE_GEOGRAPHY_EXPORT') || this.downloading() || this.busy()) return;
    this.downloading.set(true);
    this.error.set('');
    const kind = this.areas ? 'areas' : 'governorates';
    this.http
      .get('/api/v1/core/' + kind + '/export', { params: this.applied, responseType: 'blob' })
      .pipe(
        takeUntilDestroyed(this.destroy),
        finalize(() => this.downloading.set(false)),
      )
      .subscribe({
        next: (blob) => {
          const url = URL.createObjectURL(blob);
          const link = document.createElement('a');
          link.href = url;
          link.download = kind + '.xlsx';
          link.click();
          setTimeout(() => URL.revokeObjectURL(url), 1000);
        },
        error: (e) => this.error.set(errorMessage(e)),
      });
  }
}
