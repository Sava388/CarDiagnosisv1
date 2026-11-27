"""Python-зеркало выбора поправки поворота из MarkIIPrefabBuilder (шаг 2). Это не C#: проверяет только логику перебора.
Запуск: python3 correction_mirror.py
"""
import itertools
import numpy as np

EXPECTED = np.array([1.755, 1.400, 4.760]); TOL = .05
ORDER = [(90, 0, 0), (-90, 0, 0), (90, 0, 180), (-90, 0, 180), (0, 0, 0), (0, 180, 0)]


def rot(ex, ey, ez):  # Quaternion.Euler: порядок Z, X, Y
    x, y, z = np.radians([ex, ey, ez])
    rx = np.array([[1, 0, 0], [0, np.cos(x), -np.sin(x)], [0, np.sin(x), np.cos(x)]])
    ry = np.array([[np.cos(y), 0, np.sin(y)], [0, 1, 0], [-np.sin(y), 0, np.cos(y)]])
    rz = np.array([[np.cos(z), -np.sin(z), 0], [np.sin(z), np.cos(z), 0], [0, 0, 1]])
    return ry @ rx @ rz


def aabb(boxes, euler):  # boxes: список (min, max) в пространстве модели
    pts = []
    for lo, hi in boxes:
        for c in itertools.product(*zip(lo, hi)):
            pts.append(rot(*euler) @ np.array(c))
    pts = np.array(pts); return pts.min(0), pts.max(0)


def choose(shell, bumpers, wheels, hood, trunk, hood_positive=True):
    rows = []
    for e in ORDER:
        lo, hi = aabb(shell + bumpers + wheels, e); size = hi - lo
        size_ok = bool(np.all(np.abs(size - EXPECTED) <= EXPECTED * TOL))
        s_lo, s_hi = aabb(shell, e); w_lo, w_hi = aabb(wheels, e)
        roof = s_hi[1] > w_hi[1] and (s_lo[1] + s_hi[1]) / 2 > (w_lo[1] + w_hi[1]) / 2
        h = np.mean(aabb(hood, e), 0)[2]; t = np.mean(aabb(trunk, e), 0)[2]
        nose = (h > t) == hood_positive
        rows.append((e, size.round(3), size_ok, roof, h > t, nose))
    for r in rows: print(r[0], r[1], 'габарит', r[2], 'крыша', r[3], 'нос+Z', r[4])
    pick = next((r[0] for r in rows if r[2] and r[3] and r[5]), None)
    print('->', pick); return pick


def car(front_sign=1):
    # прямо стоящая машина: X ширина, Y высота, Z длина, нос (капот) на front_sign * Z
    z = front_sign
    shell = [((-.8775, .195, -2.2), (.8775, 1.4, 2.2))]
    bumpers = [((-.86, .2, -2.38 if z > 0 else 1.95), (.86, .6, -1.95 if z > 0 else 2.38))] if False else [((-.86, .2, 1.95), (.86, .6, 2.38)), ((-.86, .2, -2.38), (.86, .6, -1.95))]
    wheels = [((-.9, 0, -1.55), (-.6, .63, -1.2)), ((.6, 0, -1.55), (.9, .63, -1.2)), ((-.9, 0, 1.2), (-.6, .63, 1.55)), ((.6, 0, 1.2), (.9, .63, 1.55))]
    hood = [((-.7, .9, 0.2 * z), (.7, 1.0, 1.9 * z))] if z > 0 else [((-.7, .9, -1.9), (.7, 1.0, -.2))]
    trunk = [((-.7, .9, -1.9 * z), (.7, 1.0, -.2 * z))] if z > 0 else [((-.7, .9, .2), (.7, 1.0, 1.9))]
    return shell, bumpers, wheels, hood, trunk


def lying(model):  # та же машина, но уложенная на бок: длина по Y (как после неудачного экспорта с поворотом на -90 по X)
    inv = rot(-90, 0, 0)
    out = []
    for group in model:
        g = []
        for lo, hi in group:
            pts = np.array([inv @ np.array(c) for c in itertools.product(*zip(lo, hi))]); g.append((pts.min(0), pts.max(0)))
        out.append(g)
    return out


if __name__ == '__main__':
    print('A. модель уже стоит прямо, капот на +Z'); a = choose(*car(+1)); assert a == (0, 0, 0)
    print('B. модель прямо, капот на -Z (как в assembly_nodes.md)'); b = choose(*car(-1)); assert b == (0, 180, 0)
    print('C. модель лежит (длина по Y), после поворота +90 по X капот должен оказаться на +Z'); c = choose(*lying(car(+1)))
    assert c in ((90, 0, 0), (90, 0, 180), (-90, 0, 0), (-90, 0, 180))
    print('D. габарит не тот (масштаб x100): ничего не подходит'); d = choose(*[[(np.array(lo) * 100, np.array(hi) * 100) for lo, hi in g] for g in car(+1)]); assert d is None
    print('OK')
