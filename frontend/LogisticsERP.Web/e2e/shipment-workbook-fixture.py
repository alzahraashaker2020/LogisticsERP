import sys
from openpyxl import load_workbook
source, target, mode, governor = sys.argv[1:]
wb = load_workbook(source)
sheet = wb['البيانات']
def choice(prefix):
    values = [cell.value for col in wb['الاختيارات'].iter_cols() for cell in col if isinstance(cell.value, str) and cell.value.startswith(prefix)]
    assert values, 'Required choice missing: ' + prefix
    return values[0]
if mode == 'creation':
    for row, order, amount in [(2, 'EX-ORDER-1', '150'), (3, 'EX-ORDER-2', '-1')]:
        values = ['', '', choice('EX-M —'), choice('EX-B —'), choice(governor + '/'), order, 'عميل Excel', '01000000000', 'عنوان اختبار Excel', amount, '2', 'شحنة اختبار Excel']
        for col, value in enumerate(values, 1):
            sheet.cell(row, col, value)
elif mode == 'correct':
    assert sum(any(sheet.cell(row, col).value is not None for col in range(1, 13)) for row in range(2, sheet.max_row + 1)) == 1
    sheet.cell(2, 10, '250')
elif mode in ('receiving', 'sorting'):
    for row in (2, 3):
        assert sheet.cell(row, 1).value and sheet.cell(row, 2).value
        sheet.cell(row, 4, choice('EX-B/EX-W —'))
elif mode == 'assignment':
    sheet.cell(2, 4, choice('C:EX-C —'))
    sheet.cell(3, 4, choice('A:EX-A —'))
else:
    raise ValueError(mode)
wb.save(target)
