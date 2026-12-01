import {describePermission,screenNames} from './screen-actions';
import { inject, Injectable } from '@angular/core';
import { HttpClient, HttpErrorResponse, HttpResponse } from '@angular/common/http';
import { Auth } from './auth';
import { CanActivateFn, Router } from '@angular/router';
export interface AdminUser { userId:number;username:string;email:string|null;isActive:boolean;status:string;roleIds:number[];permissions:string[];version:string; }
export interface AdminRole {roleId:number;roleCode:string;name:string;isActive:boolean;permissions:string[];version:string;currentSessionRevoked?:boolean;}
export interface Permission {code:string;description:string;}
export interface UserBranch {userId:number;branchId?:number;isActive?:boolean;}
export const administrationPages=[{kind:'users',label:'إعدادات المستخدمين',permissions:['AUTH_USERS_READ','AUTH_ROLES_READ']},{kind:'roles',label:'الأدوار والصلاحيات',permissions:['AUTH_ROLES_READ']},{kind:'audit',label:'سجل الأمان',permissions:['AUTH_AUDIT_READ']}];
export function canAdminister(auth:Auth,kind:string){const page=administrationPages.find(x=>x.kind===kind);return !!page&&!!auth.user()?.branchAccess?.allBranches&&page.permissions.every(p=>auth.has(p));}
export const administrationGuard:CanActivateFn=route=>canAdminister(inject(Auth),route.data['kind'])||inject(Router).createUrlTree(['/access-denied']);
export function strongPassword(value:string){return value.length>=12&&value.length<=128&&/\p{Lu}/u.test(value)&&/\p{Ll}/u.test(value)&&/\p{Nd}/u.test(value)&&/[^\p{L}\p{N}]/u.test(value);}
export function administrationError(error:unknown){if(error instanceof HttpErrorResponse){if(error.status===412)return 'البيانات اتغيّرت؛ افتح السجل من جديد وراجع التعديل قبل الحفظ.';if(error.status===428)return 'أعد فتح السجل للحصول على نسخته الحالية.';if(error.status===409)return error.error?.title?.includes('last active')?'لا يمكن تعطيل آخر مسؤول للنظام أو سحب صلاحيات الإدارة منه.':'البيانات مكررة أو الإجراء يتعارض مع قواعد الأمان. راجع المستخدم أو الدور.';if(error.status===0||error.status>=500)return 'تعذر تأكيد الحفظ؛ حدّث القائمة وافتح السجل للتحقق قبل إعادة المحاولة.';if(error.status===403)return 'لا توجد صلاحية أو نطاق مناسب لإدارة المستخدمين.';if(error.status===404)return 'السجل غير موجود ضمن شركتك.';}return 'راجع البيانات وكلمة المرور والصلاحيات المطلوبة.';}
export function permissionLabel(code:string){
 const special:Record<string,string>={OPS_COURIER_LOCATIONS_READ:'عرض مواقع المناديب المشاركة',BRANCH_ALL_ACCESS:'الوصول إلى كل فروع الشركة',AUTH_USER_BRANCH_MANAGE:'إدارة ربط الموظف بالفرع',AUTH_USER_PARTY_MANAGE:'إدارة ربط حسابات البوابة',SYSTEM_DIAGNOSTICS_READ:'عرض فحص جاهزية النظام'};if(special[code])return special[code];
 const printNames:Record<string,string>={OPS_PRINT_QR:'طباعة ملصقات QR',OPS_PRINT_WAYBILL:'طباعة بوليصة الشحن',COMPANY_BRANDING_READ:'عرض هوية الشركة للطباعة',COMPANY_BRANDING_MANAGE:'تعديل هوية الشركة واللوجو'};if(printNames[code])return printNames[code];
 const description=describePermission(code);if(screenNames[description.screen])return description.action+' '+screenNames[description.screen];
 const actions:Record<string,string>={READ:'عرض',MANAGE:'إدارة',CREATE:'إنشاء',APPROVE:'اعتماد',CANCEL:'إلغاء',CONFIRM:'تأكيد',SUBMIT:'تقديم',REVIEW:'مراجعة',REQUEST:'طلب',ASSIGN:'إسناد',PICKUP:'التقاط',RECEIVE:'استلام',COMPLETE:'إكمال',REVERSE:'عكس',DISPATCH:'خروج للتسليم',COLLECT:'تحصيل',CANCEL_PICKUP:'إلغاء التقاط',RECOVER:'استرجاع',TRANSFER:'تحويل',RESOLVE:'معالجة'};
 const resources:Record<string,string>={AUTH_USERS:'المستخدمين',AUTH_ROLES:'الأدوار والصلاحيات',AUTH_USER_ROLES:'أدوار المستخدم',AUTH_AUDIT:'سجل الأمان',CORE_BRANCHES:'الفروع',CORE_WAREHOUSES:'المخازن',CORE_GEOGRAPHY:'المحافظات والمناطق',PARTY_MERCHANTS:'التجار',PARTY_COURIERS:'المندوبين',PARTY_AGENTS:'الوكلاء',PRICE_MERCHANTS:'أسعار التجار',PRICE_COURIERS:'أسعار المندوبين',PRICE_AGENTS:'أسعار الوكلاء',OPS_SHIPMENTS:'الشحنات',OPS_SORTING:'الفرز',OPS_ASSIGNMENTS:'الإسناد',OPS_DELIVERY:'التوصيل',OPS_DELIVERY_ATTEMPTS:'محاولات التوصيل',OPS_COLLECTIONS:'تحصيل البضاعة',OPS_SHIPPING_FEES:'رسوم الشحن',OPS_CASH_HANDOVERS:'العهد النقدية',OPS_RETURNS:'المرتجعات',OPS_POST_RETURNS:'مرتجعات بعد التسليم',OPS_REPORTS:'تقارير التشغيل',FIN_ACCOUNTS:'الحسابات المالية',FIN_SETTLEMENTS:'التسويات',FIN_PAYMENTS:'المدفوعات',FIN_REPORTS:'التقارير المالية',FIN_RECONCILIATION:'المطابقة المالية',FIN_CUSTOMER_REFUNDS:'رد مبالغ العملاء'};
 for(const action of Object.keys(actions).sort((a,b)=>b.length-a.length)){if(code.endsWith('_'+action)){const resource=code.slice(0,-action.length-1);return actions[action]+' '+(resources[resource]||resource);}}
 return code;
}
@Injectable({providedIn:'root'})
export class UserAdministration {
 private http=inject(HttpClient);private base='/api/v1/security';
 users(){return this.http.get<AdminUser[]>(this.base+'/users');}roles(){return this.http.get<AdminRole[]>(this.base+'/roles');}permissions(){return this.http.get<Permission[]>(this.base+'/permissions');}
 user(id:number){return this.http.get<AdminUser>(this.base+'/users/'+id);}role(id:number){return this.http.get<AdminRole>(this.base+'/roles/'+id);}
 audit(){return this.http.get<{eventId:number;userId?:number;eventCode:string;occurredAt:string;details?:string}[]>(this.base+'/audit');}
 createUser(companyId:number,username:string,email:string|null,password:string){return this.http.post<{userId:number}>(this.base+'/users',{companyId,username,email,password});}
 createRole(companyId:number,roleCode:string,name:string){return this.http.post<{roleId:number}>(this.base+'/roles',{companyId,roleCode,name});}
 saveUser(u:AdminUser,email:string|null,isActive:boolean){return this.http.put<AdminUser>(this.base+'/users/'+u.userId+'/settings',{email,isActive},{headers:{'If-Match':'"'+u.version+'"'}});}
 saveRoles(u:AdminUser,roleIds:number[]){return this.http.put<AdminUser>(this.base+'/users/'+u.userId+'/roles',{roleIds},{headers:{'If-Match':'"'+u.version+'"'}});}
 saveRole(r:AdminRole,name:string,isActive:boolean,permissions:string[]){return this.http.put<AdminRole>(this.base+'/roles/'+r.roleId+'/settings',{name,isActive,permissions},{headers:{'If-Match':'"'+r.version+'"'}});}
 resetPassword(u:AdminUser,newPassword:string){return this.http.post<AdminUser>(this.base+'/users/'+u.userId+'/reset-password',{newPassword},{headers:{'If-Match':'"'+u.version+'"'}});}
 branch(id:number){return this.http.get<UserBranch>('/api/v1/branch-access/users/'+id,{observe:'response'});}
 bindBranch(id:number,branchId:number,etag:string){return this.http.post<UserBranch>('/api/v1/branch-access/users/'+id,{branchId},{observe:'response',...(etag?{headers:{'If-Match':etag}}:{})});}
 branchActive(id:number,isActive:boolean,etag:string){return this.http.patch<UserBranch>('/api/v1/branch-access/users/'+id+'/active',{isActive},{observe:'response',headers:{'If-Match':etag}});}
}

