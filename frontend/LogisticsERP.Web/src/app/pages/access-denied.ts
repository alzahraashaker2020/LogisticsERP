import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Icon } from '../shared/icon';
@Component({
  imports: [RouterLink, Icon],
  template:
    '<section class="panel empty-state"><app-icon name="shield"/><h1>الصفحة غير متاحة لحسابك</h1><p>اطلب الصلاحية المطلوبة من مسؤول النظام.</p><a routerLink="/" class="button primary">العودة للوحة التشغيل</a></section>',
})
export class AccessDenied {}
