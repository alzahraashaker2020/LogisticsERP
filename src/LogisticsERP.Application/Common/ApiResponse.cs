namespace LogisticsERP.Application.Common;
public sealed record ApiResponse<T>(T? ViewModel,int StatusCode,string StatusMessage);

