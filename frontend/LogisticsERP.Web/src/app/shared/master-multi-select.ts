import { Component, input, output } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MasterOption } from '../core/master-data';
@Component({
  selector: 'app-master-multi-select',
  imports: [FormsModule],
  styles: [
    `
      details {
        border: 1px solid var(--border);
        border-radius: 10px;
        background: white;
        padding: 10px;
      }
      summary {
        cursor: pointer;
      }
      .options {
        max-height: 230px;
        overflow: auto;
        margin-top: 10px;
      }
      label {
        display: flex;
        align-items: center;
        gap: 8px;
        padding: 6px;
      }
      input[type='checkbox'] {
        width: auto;
        min-height: 0;
      }
      .selected {
        font-size: 12px;
        color: var(--muted);
      }
    `,
  ],
  template: `<details>
    <summary>{{ label() }} · {{ selected().length }} محدد</summary>
    <input
      [(ngModel)]="search"
      [attr.aria-label]="'بحث ' + label()"
      placeholder="ابحث بالكود أو الاسم"
      [disabled]="disabled()"
    />
    <div class="options">
      @for (option of filtered(); track option.value) {
        <label
          ><input
            type="checkbox"
            [checked]="selected().includes(option.value)"
            [disabled]="disabled() || (!option.isActive && !selected().includes(option.value))"
            (change)="toggle(option.value, $any($event.target).checked)"
          />{{ option.label }}{{ option.isActive ? '' : ' (غير نشط)' }}</label
        >
      }
    </div>
    <p class="selected">{{ selected().join('؛ ') || 'لا توجد اختيارات' }}</p>
  </details>`,
})
export class MasterMultiSelect {
  options = input<MasterOption[]>([]);
  selected = input<string[]>([]);
  label = input('اختيارات');
  disabled = input(false);
  selection = output<string[]>();
  search = '';
  filtered() {
    const query = this.search.trim().toLowerCase();
    return this.options().filter((x) => x.label.toLowerCase().includes(query));
  }
  toggle(value: string, checked: boolean) {
    if (this.disabled()) return;
    this.selection.emit(
      checked ? [...this.selected(), value] : this.selected().filter((x) => x !== value),
    );
  }
}
