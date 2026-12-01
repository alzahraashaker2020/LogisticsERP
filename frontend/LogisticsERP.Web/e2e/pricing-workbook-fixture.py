import sys
from datetime import datetime, timedelta, timezone
from openpyxl import load_workbook

source, target, mode, governor = sys.argv[1:]
wb = load_workbook(source)
sheet = wb['البيانات']
if mode == 'initial':
    options = [cell.value for column in wb['الاختيارات'].iter_cols() for cell in column if isinstance(cell.value, str) and cell.value.startswith(governor + '/')]
    assert options, 'Template lacks isolated geography option'
    start = datetime.now(timezone.utc).replace(microsecond=0) + timedelta(days=5)
    for row, fee, offset in [(2, '25.50', 0), (3, '-1', 2)]:
        values = ['', '', options[0], fee, (start + timedelta(days=offset)).strftime('%Y-%m-%dT%H:%M:%SZ'), (start + timedelta(days=offset + 1)).strftime('%Y-%m-%dT%H:%M:%SZ'), 'لا']
        for col, value in enumerate(values, 1):
            sheet.cell(row, col, value)
elif mode == 'correct':
    assert sum(any(sheet.cell(row, col).value is not None for col in range(1, 8)) for row in range(2, sheet.max_row + 1)) == 1, 'Errors workbook should contain only rejected row'
    sheet.cell(2, 4, '35')
elif mode == 'update':
    assert sheet.cell(2, 1).value, 'Downloaded prices must retain identifiers'
    sheet.cell(2, 4, '27.50')
else:
    raise ValueError(mode)
wb.save(target)

