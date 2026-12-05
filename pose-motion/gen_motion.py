import json
import os

HERE = os.path.dirname(os.path.abspath(__file__))
RAW = os.path.join(HERE, "poses_raw.json")
OUT = os.path.join(HERE, "..", "pose-dance-motion.json")

# DesktopDance 的 17 关节固定顺序
JOINTS = ["nose", "neck", "lsho", "rsho", "lelb", "relb", "lwri", "rwri",
          "root", "lhip", "rhip", "lkne", "rkne", "lank", "rank", "lear", "rear"]

ASPECT = 0.75   # 原图 900x1200，宽/高
FPS = 30
CONF = 0.9

HOLD = 45       # 每个姿势停留帧数（1.5 秒 @30fps）
TRANS = 20      # 姿势间过渡帧数（约 0.67 秒）

def vlm_to_vision(x, y):
    # VLM: 左上原点, y向下, x相对宽, y相对高
    # 输出格式跟 MotionExtractor（--extract-pose）一致：x 仍是「相对宽」，y 翻转成「相对高」。
    # 宽高比由文件里的 aspect 字段表示，读的时候由程序自己乘上；
    # 这里不能再乘一次，否则 x 会被压缩成 0.75 倍，小人看起来比参考图瘦一圈。
    return x, 1.0 - y

def smoothstep(t):
    return t * t * (3.0 - 2.0 * t)

poses = json.load(open(RAW, encoding="utf-8"))

# 转换成 vision 坐标的姿势数组
vision_poses = []
for p in poses:
    vj = {}
    for jn in JOINTS:
        x, y = p["j"][jn]
        vx, vy = vlm_to_vision(x, y)
        vj[jn] = [vx, vy]
    vision_poses.append(vj)

n = len(vision_poses)
frames = []
t = 0.0

def add_frame(vj):
    global t
    j = {}
    for jn in JOINTS:
        j[jn] = [round(vj[jn][0], 4), round(vj[jn][1], 4), CONF]
    frames.append({"t": round(t, 4), "j": j})
    t += 1.0 / FPS

def lerp(a, b, k):
    return a + (b - a) * k

def blend_pose(pa, pb, k):
    return {jn: [lerp(pa[jn][0], pb[jn][0], k), lerp(pa[jn][1], pb[jn][1], k)] for jn in JOINTS}

seg_len = (HOLD + TRANS) / FPS   # 每个姿势占用的秒数
poses_info = []
for i in range(n):
    cur = vision_poses[i]
    nxt = vision_poses[(i + 1) % n]
    poses_info.append({
        "name": poses[i]["name"],
        "start": round(i * seg_len, 4),
        "end": round((i + 1) * seg_len, 4),
    })
    # 停留：重复当前姿势
    for _ in range(HOLD):
        add_frame(cur)
    # 过渡：smoothstep 插值到下一个姿势
    for f in range(1, TRANS + 1):
        k = smoothstep(f / TRANS)
        add_frame(blend_pose(cur, nxt, k))

out = {
    "frames": frames,
    "fps": FPS,
    "cuts": [],
    "aspect": ASPECT,
    "poses": poses_info,
}

json.dump(out, open(OUT, "w", encoding="utf-8"), ensure_ascii=False, separators=(",", ":"))
print("生成完成")
print("姿势数:", n)
print("总帧数:", len(frames))
print("总时长(秒):", round(len(frames) / FPS, 1))
print("输出:", OUT)
