# make-yunet.py - YuNet (OpenCV zoo, MIT) מ-ONNX לקובץ קטן שהתוכנה מטמיעה: assets\models\yunet.bin
# הרשת רצה בקוד שלנו (src\FaceNet.cs) - בלי ONNX Runtime ובלי המנוע של ווינדוס (Windows ML בווינדוס 10 ישן לא מכיר opset 11).
# הרצה (פעם אחת, כשמחליפים רשת):
#   python -m uv run --no-project --with onnx --with numpy python -I build\make-yunet.py <face_detection_yunet_2023mar.onnx> assets\models\yunet.bin
# המבנה (little-endian): "SYUN", גרסה 1; טנזורים קבועים (שם, ממדים, סוג: 1 = float16, 2 = int64, 3 = float32, ערכים);
# צמתים לפי הסדר (פעולה, קלטים, פלטים, תכונות: 0 int, 1 ints, 2 float, 3 string); שם הקלט; שמות הפלטים.
import struct
import sys

import numpy as np
import onnx
from onnx import helper, numpy_helper

src, dst = sys.argv[1], sys.argv[2]
m = onnx.load(src)
g = m.graph
out = bytearray(b'SYUN') + struct.pack('<i', 1)


def s(x):
    b = x.encode('utf-8')
    return struct.pack('<i', len(b)) + b


inits = list(g.initializer)
out += struct.pack('<i', len(inits))
for t in inits:
    a = numpy_helper.to_array(t)
    out += s(t.name) + struct.pack('<i', a.ndim) + b''.join(struct.pack('<i', d) for d in a.shape)
    if a.dtype == np.int64:
        out += struct.pack('<ii', 2, a.size) + a.astype('<i8').tobytes()
    else:
        # דיוק מלא (3): אותם מספרים כמו ONNX Runtime ו-MooviMaker; חצי דיוק (1) חוסך 100KB ומזיז ציונים
        out += struct.pack('<ii', 3, a.size) + a.astype('<f4').tobytes()

KINDS = {'Conv', 'Relu', 'MaxPool', 'Resize', 'Add', 'Transpose', 'Reshape', 'Sigmoid'}
out += struct.pack('<i', len(g.node))
for n in g.node:
    assert n.op_type in KINDS, n.op_type
    out += s(n.op_type) + struct.pack('<i', len(n.input)) + b''.join(s(i) for i in n.input)
    out += struct.pack('<i', len(n.output)) + b''.join(s(o) for o in n.output)
    out += struct.pack('<i', len(n.attribute))
    for a in n.attribute:
        v = helper.get_attribute_value(a)
        out += s(a.name)
        if isinstance(v, int):
            out += struct.pack('<bq', 0, v)
        elif isinstance(v, float):
            out += struct.pack('<bf', 2, v)
        elif isinstance(v, bytes):
            out += struct.pack('<b', 3) + s(v.decode('utf-8'))
        elif isinstance(v, list) and all(isinstance(x, int) for x in v):
            out += struct.pack('<bi', 1, len(v)) + b''.join(struct.pack('<q', x) for x in v)
        else:
            raise ValueError((n.op_type, a.name, v))

init_names = {t.name for t in inits}
inp = [i.name for i in g.input if i.name not in init_names]
assert len(inp) == 1
out += s(inp[0]) + struct.pack('<i', len(g.output)) + b''.join(s(o.name) for o in g.output)
open(dst, 'wb').write(out)

# כמה עבודה לתמונה של 640x384 (כפל-חיבור): לקונבולוציה - הפלט כפול הגרעין
shapes = {inp[0]: (3, 384, 640)}
arrs = {t.name: numpy_helper.to_array(t) for t in inits}
macs = 0
for n in g.node:
    if n.op_type == 'Conv':
        c, h, w = shapes[n.input[0]]
        wt = arrs[n.input[1]]
        st = [a for a in n.attribute if a.name == 'strides']
        stv = helper.get_attribute_value(st[0])[0] if st else 1
        oh, ow = (h + stv - 1) // stv, (w + stv - 1) // stv
        shapes[n.output[0]] = (wt.shape[0], oh, ow)
        macs += wt.size * oh * ow
    elif n.op_type == 'MaxPool':
        c, h, w = shapes[n.input[0]]
        shapes[n.output[0]] = (c, h // 2, w // 2)
    elif n.op_type == 'Resize':
        c, h, w = shapes[n.input[0]]
        shapes[n.output[0]] = (c, h * 2, w * 2)
    elif n.op_type in ('Relu', 'Add') and n.input[0] in shapes:
        shapes[n.output[0]] = shapes[n.input[0]]
print('%s: %d bytes, %d nodes, %.0f M multiply-adds at 640x384' % (dst, len(out), len(g.node), macs / 1e6))
