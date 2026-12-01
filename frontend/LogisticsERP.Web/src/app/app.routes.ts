import {platformGuard} from './core/platform-session';
import { Routes } from '@angular/router';

import { signedInGuard, permissionGuard, anyPermissionGuard, cashLeaveGuard, workspaceGuard } from './core/auth';
import { deliveryPermissions } from './core/delivery';
import { cashPermissions, handoverPermissions } from './core/cash';
import { returnPermissions } from './core/returns';
import { financePermissions } from './core/finance';
import { masterPages } from './core/master-data';
import { pricingPages, pricingGuard } from './core/pricing';
import { reportPages, reportsGuard } from './core/reports';
import { administrationPages, administrationGuard } from './core/user-administration';
export const routes: Routes = [
 {path:"platform/tenants/:company",title:"إدارة الشركة",canActivate:[platformGuard],loadComponent:()=>import("./pages/platform-tenant").then(m=>m.PlatformTenantPage)},
 {path:"platform",title:"إدارة منصة SaaS",loadComponent:()=>import("./pages/platform").then(m=>m.PlatformPage)},
  {
    path: 'login',
    title: 'تسجيل الدخول | لوجستكس',
    loadComponent: () => import('./pages/login').then((m) => m.Login),
  },
  {
    path: '',
    canActivate: [signedInGuard],
    loadComponent: () => import('./pages/shell').then((m) => m.Shell),
    canActivateChild:[workspaceGuard],
    children: [
      {path:'settings/company-branding',title:'هوية الشركة والطباعة',data:{permission:'COMPANY_BRANDING_READ'},canActivate:[permissionGuard],loadComponent:()=>import('./pages/company-branding').then(m=>m.CompanyBrandingPage)},
      {path:'my-shipments',title:'شحناتي',loadComponent:()=>import('./pages/party-portal').then(m=>m.PartyPortal)},
      {path:'shipment-print',title:'طباعة الشحنات',data:{permissions:['OPS_PRINT_QR','OPS_PRINT_WAYBILL'],requiresShipmentRead:true},canActivate:[anyPermissionGuard],loadComponent:()=>import('./pages/shipment-print').then(m=>m.ShipmentPrint)},
      {path:'courier-locations',title:'مواقع المناديب',data:{permission:'OPS_COURIER_LOCATIONS_READ'},canActivate:[permissionGuard],loadComponent:()=>import('./pages/courier-locations').then(m=>m.CourierLocations)},
      ...administrationPages.map(item=>({path:'settings/'+item.kind,title:item.label+' | لوجستكس',data:{kind:item.kind},canActivate:[administrationGuard],canDeactivate:[cashLeaveGuard],loadComponent:()=>import('./pages/user-administration').then(m=>m.UserAdministrationPage)})),
      {path:'reports',title:'مركز التقارير | لوجستكس',canActivate:[reportsGuard],loadComponent:()=>import('./pages/reports').then(m=>m.ReportsPage)},
      ...reportPages.map(item=>({path:'reports/'+item.kind,title:item.label+' | لوجستكس',data:{kind:item.kind},canActivate:[reportsGuard],canDeactivate:[cashLeaveGuard],loadComponent:()=>import('./pages/reports').then(m=>m.ReportsPage)})),
      ...pricingPages.map(item => ({
        path: 'pricing/' + item.kind,
        title: item.label + ' | لوجستكس',
        data: { kind: item.kind, permission: 'PRICE_' + item.code + '_READ' },
        canActivate: [pricingGuard], canDeactivate: [cashLeaveGuard],
        loadComponent: () => import('./pages/pricing').then(m => m.PricingPage),
      })),
      ...masterPages.map((item) => ({
        path: 'master-data/' + item.kind,
        title: item.label + ' | لوجستكس',
        data: { kind: item.kind, permission: item.permission },
        canActivate: [permissionGuard],
        canDeactivate: [cashLeaveGuard],
        loadComponent: () => import('./pages/master-data').then((m) => m.MasterDataPage),
      })),
      ...(['governorates', 'areas'] as const).map((kind) => ({
        path: kind,
        title: (kind === 'areas' ? 'المناطق' : 'المحافظات') + ' | لوجستكس',
        data: { kind, permission: 'CORE_GEOGRAPHY_READ' },
        canActivate: [permissionGuard],
        loadComponent: () => import('./pages/geography').then((m) => m.Geography),
      })),
      {
        path: '',
        title: 'لوحة التشغيل | لوجستكس',
        loadComponent: () => import('./pages/dashboard').then((m) => m.Dashboard),
      },
      {
        path: 'shipments',
        title: 'الشحنات | لوجستكس',
        data: { permission: 'OPS_SHIPMENTS_READ' },
        canActivate: [permissionGuard],
        loadComponent: () => import('./pages/shipments').then((m) => m.Shipments),
      },
      {
        path: 'shipments/new',
        title: 'إنشاء شحنة | لوجستكس',
        data: { permission: 'OPS_SHIPMENTS_CREATE' },
        canActivate: [permissionGuard],
        canDeactivate: [cashLeaveGuard],
        loadComponent: () => import('./pages/shipment-create').then((m) => m.ShipmentCreate),
      },
      {
        path: 'receiving',
        title: 'استلام الشحنات | لوجستكس',
        data: { permission: 'OPS_SHIPMENTS_RECEIVE', mode: 'receiving' },
        canActivate: [permissionGuard],
        canDeactivate: [cashLeaveGuard],
        loadComponent: () => import('./pages/shipment-workbench').then((m) => m.ShipmentWorkbench),
      },
      {
        path: 'sorting',
        title: 'فرز الشحنات | لوجستكس',
        data: { permission: 'OPS_SORTING_CREATE', mode: 'sorting' },
        canActivate: [permissionGuard],
        canDeactivate: [cashLeaveGuard],
        loadComponent: () => import('./pages/shipment-workbench').then((m) => m.ShipmentWorkbench),
      },
      {
        path: 'shipments/:id',
        title: 'تفاصيل الشحنة | لوجستكس',
        data: { permission: 'OPS_SHIPMENTS_READ' },
        canActivate: [permissionGuard],
        loadComponent: () => import('./pages/shipment-detail').then((m) => m.ShipmentDetail),
      },
      {
        path: 'delivery',
        title: 'الإسناد والتوصيل | لوجستكس',
        data: { permissions: deliveryPermissions, requiresShipmentRead: true },
        canActivate: [anyPermissionGuard],
        canDeactivate: [cashLeaveGuard],
        loadComponent: () => import('./pages/delivery-workflow').then((m) => m.DeliveryWorkflow),
      },
      {
        path: 'profile',
        title: 'ملفي الشخصي | لوجستكس',
        loadComponent: () => import('./pages/profile').then((m) => m.Profile),
      },
      {
        path: 'collections',
        title: 'تحصيل الشحنات | لوجستكس',
        data: { permissions: cashPermissions, requiresShipmentRead: true },
        canActivate: [anyPermissionGuard],
        canDeactivate: [cashLeaveGuard],
        loadComponent: () => import('./pages/cash-collections').then((m) => m.CashCollections),
      },
      {
        path: 'cash-handovers',
        title: 'العهدة النقدية | لوجستكس',
        data: { permissions: handoverPermissions },
        canActivate: [anyPermissionGuard],
        canDeactivate: [cashLeaveGuard],
        loadComponent: () => import('./pages/cash-handovers').then((m) => m.CashHandovers),
      },
      {
        path: 'bulk-assignments',
        title: 'الإسناد الجماعي | لوجستكس',
        data: {
          mode: 'assignment',
          permissions: ['OPS_ASSIGNMENTS_CREATE'],
          requiresShipmentRead: true,
        },
        canActivate: [anyPermissionGuard],
        canDeactivate: [cashLeaveGuard],
        loadComponent: () => import('./pages/bulk-operations').then((m) => m.BulkOperations),
      },
      {
        path: 'bulk-collections',
        title: 'التحصيل الجماعي | لوجستكس',
        data: {
          mode: 'cash',
          permissions: ['OPS_COLLECTIONS_CREATE', 'OPS_SHIPPING_FEES_COLLECT'],
          requiresShipmentRead: true,
        },
        canActivate: [anyPermissionGuard],
        canDeactivate: [cashLeaveGuard],
        loadComponent: () => import('./pages/bulk-operations').then((m) => m.BulkOperations),
      },
      {
        path: 'access-denied',
        title: 'صلاحيات الحساب | لوجستكس',
        loadComponent: () => import('./pages/access-denied').then((m) => m.AccessDenied),
      },
      {
        path: 'returns',
        title: 'المرتجعات | لوجستكس',
        data: { permissions: returnPermissions, requiresShipmentRead: true },
        canActivate: [anyPermissionGuard],
        canDeactivate: [cashLeaveGuard],
        loadComponent: () => import('./pages/returns-workflow').then((m) => m.ReturnsWorkflow),
      },
      ...(['settlements', 'payments'] as const).map((kind) => ({
        path: kind,
        title: (kind === 'settlements' ? 'التسويات' : 'المدفوعات') + ' | لوجستكس',
        data: { kind, permissions: financePermissions },
        canActivate: [anyPermissionGuard],
        canDeactivate: [cashLeaveGuard],
        loadComponent: () => import('./pages/finance-workflow').then((m) => m.FinanceWorkflow),
      })),
      { path: '**', redirectTo: '' },
    ],
  },
];




