import {Injectable,inject} from '@angular/core';
import {HttpClient,HttpParams} from '@angular/common/http';
export interface ExcelAction{canImport?:boolean;canExport?:boolean;code:string;family:string;action:string;label:string;}
export interface ActionPreview{token:string;rows:{input:{row:number;values:Record<string,string>};status:string;message:string|null;targetId:number|null;amount:number|null}[];}
export interface ActionOutcome{rows:{row:number;status:string;message:string|null;id:number|null;reference:string|null}[];errorsToken:string|null;}
@Injectable({providedIn:'root'})export class ActionExcel {
 private http=inject(HttpClient);actions(){return this.http.get<ExcelAction[]>('/api/v1/workbook-actions');}
 template(code:string,empty:boolean,filters:Record<string,number>){let params=new HttpParams().set('empty',empty);for(const[k,v]of Object.entries(filters))if(v>0)params=params.set(k,v);return this.http.get('/api/v1/workbook-actions/'+code+'/template',{params,responseType:'blob'});}
 verify(code:string,file:File){const form=new FormData();form.append('file',file);return this.http.post<ActionPreview>('/api/v1/workbook-actions/'+code+'/verify',form);}
 save(code:string,token:string){return this.http.post<ActionOutcome>('/api/v1/workbook-actions/'+code+'/import',{token});}
 errors(code:string,token:string){return this.http.post('/api/v1/workbook-actions/'+code+'/errors',{token},{responseType:'blob'});}
}
