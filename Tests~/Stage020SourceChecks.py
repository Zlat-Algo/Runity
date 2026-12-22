"""Проверки исходников 1.13.6; не заменяют Unity Editor."""
from pathlib import Path
import re
import subprocess
import sys
root = Path(__file__).resolve().parents[1]
subprocess.run([sys.executable, str(root / "Tests~/Stage018SourceChecks.py")], check=True)
sources = "\n".join(p.read_text(encoding="utf-8-sig")
    for folder in ("Editor", "Runtime/Scripts") for p in (root / folder).rglob("*.cs"))
project = [int(x) for x in re.findall(r'\[MenuItem\("Assets/Runity/[^"]+", false, (-?\d+)\)\]', sources)]
create = sorted(set(int(x) for x in re.findall(r'\[MenuItem\("Assets/Create/Runity/[^"]+", false, (-?\d+)\)\]', sources)))
assert project and all(n < 0 or p == "Assets/Runity/Редактировать анимацию" for p, n in re.findall(r'\[MenuItem\("(Assets/Runity/[^"]+)", false, (-?\d+)\)\]', sources) for n in [int(n)])
assert create and all(b-a < 10 for a,b in zip(create,create[1:]))
assert 'Assets/Create/Runity/Интерфейс/Экран загрузки' in sources
assert 'Assets/Runity/Персонажи/Создать манекен' not in sources
assert 'Rigidbody|m_IsKinematic' in sources and 'Rigidbody|m_LinearDamping' in sources
for name in ('ПовернутьНаправление', 'ПовернутьВолны', 'ПовернутьПеренос'):
    assert f'public void {name}(Дробное градусы)' in sources
print('PASS: меню, поля физических тел, методы направления')
