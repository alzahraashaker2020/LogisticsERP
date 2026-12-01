import sys, json
from openpyxl import load_workbook
source,target,raw=sys.argv[1:]
wb=load_workbook(source); s=wb['البيانات']; values=json.loads(raw)
key=s.cell(2,3).value
for row in s.iter_rows(min_row=2):
    for cell in row: cell.value=None
s.cell(2,3,key)
for cell in s[1]:
    if cell.value in values: s.cell(2,cell.column,str(values[cell.value]))
wb.save(target)
