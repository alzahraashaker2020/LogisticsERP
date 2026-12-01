export interface Tokens {
  accessToken: string;
  refreshToken: string;
  expiresInSeconds: number;
}
export interface User {
  userId: number;
  companyId: number;
  username: string;
  permissions: string[];
  partyAccess?: {userId:number;companyId:number;partyType:'MERCHANT'|'COURIER'|'AGENT';partyId:number;isActive:boolean;partyActive:boolean}|null;
  branchAccess: {
    branchId: number | null;
    assigned: boolean;
    isActive: boolean;
    branchActive: boolean;
    allBranches: boolean;
  } | null;
}
export interface Page<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
}
export interface Branch {
  branchId: number;
  name: string;
  branchCode: string;
  isActive: boolean;
}
export interface Shipment {
  governorateId: number;
  areaId: number;
  id: number;
  trackingNo: string;
  customerName: string;
  customerMobile: string;
  customerAddress: string;
  orderAmount: number;
  itemCount: number;
  status: string;
  location: string;
  branchId: number;
  merchantId: number;
  createdAt: string;
}
export interface Summary {
  shipmentsCreated: number;
  shipmentsByCurrentStatus: { status: string; count: number }[];
  currentCustodyCount: number;
  currentCustodyByType: { holderType: string; count: number }[];
  deliveryAttemptCount: number;
  attemptedShipmentCount: number;
  returnRequestCount: number;
}
export interface Waiting {
  id: number;
  trackingNo: string;
  status: string;
  stage: string;
  waitingSinceUtc: string;
  waitingSeconds: number;
  isOverdue: boolean;
  dueAtUtc: string | null;
}
export const statusNames: Record<string, string> = {
  CREATED: 'تم الإنشاء',
  RECEIVED_FROM_MERCHANT: 'تم الاستلام',
  SORTED: 'تم الفرز',
  ASSIGNED_TO_COURIER: 'أُسندت للمندوب',
  ASSIGNED_TO_AGENT: 'أُسندت للوكيل',
  RECEIVED_BY_COURIER: 'بعهدة المندوب',
  RECEIVED_BY_AGENT: 'بعهدة الوكيل',
  OUT_FOR_DELIVERY: 'خرجت للتسليم',
  DELIVERED: 'تم التسليم',
  CUSTOMER_REFUSED: 'رفض العميل',
  RETURN_REQUESTED: 'طلب مرتجع',
  RETURN_APPROVED: 'مرتجع معتمد',
  RETURN_IN_TRANSIT: 'المرتجع في الطريق',
  RETURNED_TO_WAREHOUSE: 'عاد للمخزن',
  RETURNED_TO_MERCHANT: 'عاد للتاجر',
  MISSING_FROM_MERCHANT: 'لم تُستلم من التاجر',
  CANCELLED: 'ملغاة',
};
export const stageNames: Record<string, string> = {
  RECEIPT: 'انتظار الاستلام',
  RECEIPT_EXCEPTION: 'مشكلة استلام',
  SORTING: 'انتظار الفرز',
  ASSIGNMENT: 'انتظار الإسناد',
  HANDOVER: 'تسليم العهدة',
  DISPATCH: 'الخروج للتسليم',
  DELIVERY_ATTEMPT: 'محاولة التوصيل',
  RETURN_REVIEW: 'مراجعة المرتجع',
  RETURN_START: 'بدء المرتجع',
  RETURN_TRANSPORT: 'نقل المرتجع',
  MERCHANT_HANDOVER: 'التسليم للتاجر',
};
export function statusLabel(value: string) {
  return statusNames[value] ?? 'حالة أخرى';
}
export function statusTone(value: string) {
  return value === 'DELIVERED'
    ? 'success'
    : ['CUSTOMER_REFUSED', 'CANCELLED', 'MISSING_FROM_MERCHANT'].includes(value)
      ? 'danger'
      : value.includes('RETURN')
        ? 'warning'
        : 'info';
}
