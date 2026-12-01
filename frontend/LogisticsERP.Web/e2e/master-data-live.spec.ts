import { test, expect, openNavigationSections } from './api-test';
import { join } from 'node:path';
test.skip(process.env['ERP_OPERATIONS_TESTMODE']!=='YES','Isolated harness only.');
test('all five master pages support manual entry, preview, partial import, errors and reupload',async({page,request})=>{
  const errors:string[]=[];page.on('pageerror',e=>errors.push(e.message));
  const response=await request.post('/api/v1/auth/login',{data:{companyId:Number(process.env['ERP_OP_COMPANY']),username:process.env['ERP_OP_USERNAME'],password:process.env['ERP_OP_PASSWORD']}});expect(response.status()).toBe(200);const tokens=await response.json();const headers={Authorization:'Bearer '+tokens.accessToken};
  try{
    const readiness=await request.get('/api/v1/system/database-readiness',{headers});expect((await readiness.json()).database).toBe('LogisticsERP_UpgradeValidation');
    for(const code of ['UI-B1','UI-B2']){const branch=await request.post('/api/v1/core/branches',{headers,data:{branchCode:code,name:code}});expect(branch.status()).toBe(201);}
    await page.goto('/login');await page.getByLabel('رقم الشركة',{exact:true}).fill(process.env['ERP_OP_COMPANY']!);await page.getByLabel('اسم المستخدم',{exact:true}).fill(process.env['ERP_OP_USERNAME']!);await page.getByLabel('كلمة المرور',{exact:true}).fill(process.env['ERP_OP_PASSWORD']!);await page.getByRole('button',{name:'تسجيل الدخول',exact:true}).click();await openNavigationSections(page);await expect(page.getByRole('heading',{name:'كل حركة، في مكانها.'})).toBeVisible();
    const pages=[['branches','الفروع'],['warehouses','المخازن'],['merchants','التجار'],['couriers','المندوبون'],['agents','الوكلاء']];
    for(const [kind,label] of pages){
      await page.locator('aside').getByRole('link',{name:label,exact:true}).click();await expect(page.getByRole('heading',{name:label,exact:true})).toBeVisible();await expect(page.getByText('جارٍ تحميل البيانات…',{exact:true})).toHaveCount(0);
      await page.getByLabel('الكود',{exact:true}).fill('UI-MANUAL');await page.getByLabel('الاسم',{exact:true}).fill('Manual record');
      if(kind==='warehouses'||kind==='couriers')await page.getByLabel('الفرع',{exact:true}).selectOption('UI-B1');
      if(['merchants','couriers','agents'].includes(kind))await page.getByLabel('الهاتف',{exact:true}).fill('01000000123');
      if(kind==='merchants'||kind==='agents'){
        const picker=page.locator('app-master-multi-select').filter({hasText:'الفروع المرتبطة'});await picker.locator('summary').click();await picker.getByRole('checkbox').first().check();await picker.locator('summary').click();
      }
      await page.getByRole('button',{name:'حفظ السجل',exact:true}).click();await expect(page.getByText('تمت الإضافة',{exact:true})).toBeVisible();await expect(page.locator('tbody').first()).toContainText('UI-MANUAL');
      await page.getByRole('button',{name:'تعديل UI-MANUAL',exact:true}).click();await expect(page.getByLabel('الكود',{exact:true})).toHaveAttribute('readonly','');await page.getByLabel('الاسم',{exact:true}).fill('Manual edited');await page.getByRole('button',{name:'حفظ السجل',exact:true}).click();await expect(page.getByText('تم التعديل',{exact:true})).toBeVisible();
      const template=page.waitForEvent('download');await page.getByRole('button',{name:'تنزيل قالب Excel',exact:true}).click();expect((await template).suggestedFilename()).toBe(kind+'-template.xlsx');
      await page.getByLabel('ملف Excel',{exact:true}).setInputFiles(join(process.env['ERP_MASTER_FIXTURE_ROOT']!,kind+'-import.xlsx'));
      await page.getByRole('button',{name:'التحقق من الملف',exact:true}).click();await expect(page.getByRole('heading',{name:'معاينة قبل الحفظ',exact:true})).toBeVisible();await expect(page.getByText('نفس الكود مكرر بقيم مختلفة داخل الملف؛ لم يتم حفظ أي صف من المجموعة.',{exact:true})).toHaveCount(0);
      await page.getByRole('button',{name:'حفظ الصفوف السليمة',exact:true}).click();await expect(page.getByRole('heading',{name:'نتيجة الحفظ',exact:true})).toBeVisible();await expect(page.getByText(/تمت الإضافة: 1 · تم التعديل: 1 · بدون تغيير: 0 · لم تُحفظ: 1/)).toBeVisible();
      const failed=page.waitForEvent('download');await page.getByRole('button',{name:'تنزيل الصفوف التي لم تُحفظ',exact:true}).click();const file=await failed;expect(file.suggestedFilename()).toBe(kind+'-not-saved.xlsx');expect(await file.failure()).toBeNull();await file.saveAs('screenshots/'+kind+'-not-saved.xlsx');
      await page.getByLabel('ملف Excel',{exact:true}).setInputFiles(join(process.env['ERP_MASTER_FIXTURE_ROOT']!,kind+'-corrected.xlsx'));await page.getByRole('button',{name:'التحقق من الملف',exact:true}).click();await page.getByRole('button',{name:'حفظ الصفوف السليمة',exact:true}).click();await expect(page.getByText(/تمت الإضافة: 1 · تم التعديل: 0 · بدون تغيير: 0 · لم تُحفظ: 0/)).toBeVisible();
      const snapshot=await request.get('/api/v1/master-data/'+kind,{headers});const body=await snapshot.json();expect(body.snapshot.records.filter((r:{values:Record<string,string>})=>['UI-MANUAL','UI-EXCEL','UI-BAD'].includes(r.values['code'])).length).toBe(3);
      if(kind!=='branches'&&kind!=='warehouses')expect(body.snapshot.records.find((r:{values:Record<string,string>})=>r.values['code']==='UI-EXCEL').values.mobile).toBe('01000000123');
      if(kind==='agents'){await page.evaluate(()=>{if(document.activeElement instanceof HTMLElement)document.activeElement.blur();window.scrollTo(0,0);});await page.screenshot({path:'screenshots/master-data-desktop.png',fullPage:true,animations:'disabled'});await page.setViewportSize({width:390,height:844});await page.screenshot({path:'screenshots/master-data-mobile.png',fullPage:true,animations:'disabled'});}
    }
    expect(errors).toEqual([]);await page.getByRole('button',{name:'تسجيل الخروج',exact:true}).click();await expect(page).toHaveURL(/\/login/);
  }finally{await request.post('/api/v1/auth/logout',{headers,data:{refreshToken:tokens.refreshToken}});}
});

