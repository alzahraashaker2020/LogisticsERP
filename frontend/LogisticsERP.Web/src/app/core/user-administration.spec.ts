import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting,HttpTestingController } from '@angular/common/http/testing';
import { ActivatedRoute,provideRouter,Router } from '@angular/router';
import { Auth } from './auth';
import { AdminUser,UserAdministration,strongPassword,canAdminister,permissionLabel } from './user-administration';
import { UserAdministrationPage } from '../pages/user-administration';
import { vi } from 'vitest';
const user:AdminUser={userId:2,username:'employee',email:null,isActive:true,status:'ACTIVE',roleIds:[3],permissions:[],version:'A'.repeat(64)};
describe('User administration safeguards',()=>{
 it('hides administration from branch staff or users without the required read permissions',()=>{
  const auth={has:()=>true,user:()=>({branchAccess:{allBranches:false}})} as unknown as Auth;expect(canAdminister(auth,'users')).toBe(false);
  const reader={has:(p:string)=>p==='AUTH_USERS_READ',user:()=>({branchAccess:{allBranches:true}})} as unknown as Auth;expect(canAdminister(reader,'users')).toBe(false);expect(canAdminister(reader,'roles')).toBe(false);
 });
 it('matches password length, Unicode letter cases, digit and special-character requirements',()=>{
  expect(strongPassword('Aa1!abcdefg')).toBe(false);expect(strongPassword('Aa1!abcdefghij')).toBe(true);expect(strongPassword('Ωω1!abcdefghij')).toBe(true);expect(strongPassword('123456789012!')).toBe(false);expect(strongPassword('Aa1!'+ 'x'.repeat(128))).toBe(false);
 });
 it('labels all-branches access clearly rather than treating it as an ordinary branch',()=>{
  expect(permissionLabel('BRANCH_ALL_ACCESS')).toBe('الوصول إلى كل فروع الشركة');expect(permissionLabel('FIN_PAYMENTS_CONFIRM')).toBe('تأكيد المدفوعات');
 });
 beforeEach(()=>TestBed.configureTestingModule({providers:[provideHttpClient(),provideHttpClientTesting(),provideRouter([]),{provide:ActivatedRoute,useValue:{snapshot:{data:{kind:'users'}}}},{provide:Auth,useValue:{has:(p:string)=>p.startsWith('AUTH_'),user:()=>({userId:1,companyId:99,branchAccess:{allBranches:true}}),clear:vi.fn()}}]}));
 afterEach(()=>TestBed.inject(HttpTestingController).verify());
 async function page(){const fixture=TestBed.createComponent(UserAdministrationPage),http=TestBed.inject(HttpTestingController);http.expectOne('/api/v1/security/roles').flush([]);await Promise.resolve();http.expectOne('/api/v1/security/permissions').flush([]);await Promise.resolve();http.expectOne('/api/v1/security/users').flush([]);await fixture.whenStable();fixture.componentInstance.setUser({...user});return fixture.componentInstance;}
 it('preserves the exact record version when replacing roles or resetting a password',()=>{
  const api=TestBed.inject(UserAdministration),http=TestBed.inject(HttpTestingController);api.saveRoles(user,[5,7]).subscribe();const roles=http.expectOne('/api/v1/security/users/2/roles');expect(roles.request.headers.get('If-Match')).toBe('"'+user.version+'"');expect(roles.request.body).toEqual({roleIds:[5,7]});roles.flush(user);
  api.resetPassword(user,'Aa1!abcdefghij').subscribe();const password=http.expectOne('/api/v1/security/users/2/reset-password');expect(password.request.headers.get('If-Match')).toBe('"'+user.version+'"');expect(password.request.body).toEqual({newPassword:'Aa1!abcdefghij'});password.flush(user);
 });
 it('clears password fields immediately when a reset is sent and retains old version on an uncertain response',async()=>{
  const p=await page(),http=TestBed.inject(HttpTestingController);p.replacement='Aa1!abcdefghij';p.replacementConfirm=p.replacement;const call=p.resetPassword();const request=http.expectOne('/api/v1/security/users/2/reset-password');expect(p.replacement).toBe('');expect(p.replacementConfirm).toBe('');request.flush('Unavailable',{status:503,statusText:'Unavailable'});await call;expect(p.user()?.version).toBe(user.version);expect(p.error()).toContain('حدّث القائمة');
 });
 it('rejects self reset and mismatched confirmations before contacting the API',async()=>{
  const p=await page(),http=TestBed.inject(HttpTestingController);p.replacement='Aa1!abcdefghij';p.replacementConfirm='DifferentPassword1!';await p.resetPassword();http.expectNone('/api/v1/security/users/2/reset-password');p.setUser({...user,userId:1});p.replacement='Aa1!abcdefghij';p.replacementConfirm=p.replacement;await p.resetPassword();http.expectNone('/api/v1/security/users/1/reset-password');
 });
 it('clears the acting user session after editing their own account successfully',async()=>{
  const p=await page(),http=TestBed.inject(HttpTestingController),router=TestBed.inject(Router);vi.spyOn(router,'navigate').mockResolvedValue(true);p.setUser({...user,userId:1});p.email='changed@example.invalid';const call=p.saveUser();http.expectOne('/api/v1/security/users/1/settings').flush({...user,userId:1,email:p.email,version:'B'.repeat(64)});await call;expect(TestBed.inject(Auth).clear).toHaveBeenCalled();expect(router.navigate).toHaveBeenCalledWith(['/login']);expect(p.canLeave()).toBe(true);
 });
});

