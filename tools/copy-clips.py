"""Copies named clips out of an Ogre .skeleton file into a new one under new names.

Usage: python3 -I copy-clips.py <source.skeleton> <out.skeleton> <old>=<new>[@dx,dy,dz][^yaw,roll] [...]

Keeps the source's header, bones, bone parents and blend mode byte for byte; writes only the listed animations, renamed. A clip may be
copied more than once under several names. @dx,dy,dz moves the copy: it is added to every key of the root bone (the bone without a parent),
in the model's frame (units of 0.1 m; the game's clips lie with the head toward -Z and the front toward +X). ^yaw,roll turns the copy
first, in degrees, about a pivot 3.5 units toward -Z (the chest of a lying body) from the root's mean place: roll about the model's Z (positive
lifts +Y toward -X), then yaw about its Y (positive turns +X toward -Z; counterclockwise seen from above). Animation links are dropped.
Serializer versions 1.80 and 1.10 (what Kenshi and Kenshi Animations ship).
"""
import math
import struct
import sys

HEADER, BLEND_MODE, BONE, BONE_PARENT, ANIMATION, ANIMATION_LINK = 0x1000, 0x1010, 0x2000, 0x3000, 0x4000, 0x5000
BASE_INFO, TRACK, KEY_FRAME = 0x4010, 0x4100, 0x4110
CHUNK = 6  # u16 id + u32 length
BONE_WITHOUT_SCALE = CHUNK + 2 + 12 + 16


def string_end(data, at):
    return data.index(b"\n", at)


def copy(source, wanted):
    """The new file's bytes; wanted is a list of (old name, new name, (dx, dy, dz))."""
    data = open(source, "rb").read()
    (head,) = struct.unpack_from("<H", data, 0)
    if head != HEADER:
        raise SystemExit(f"{source}: not an Ogre skeleton")
    at = string_end(data, 2) + 1
    if data[2:at - 1] not in (b"[Serializer_v1.80]", b"[Serializer_v1.10]"):
        raise SystemExit(f"{source}: unsupported version {data[2:at - 1]!r}")

    kept = [data[:at]]
    clips = {}
    handles, children, binds = set(), set(), {}
    while at < len(data):
        start = at
        cid, length = struct.unpack_from("<HI", data, at)
        at += CHUNK
        if cid == BONE:
            name_end = string_end(data, at)
            (handle,) = struct.unpack_from("<H", data, name_end + 1)
            handles.add(handle)
            binds[handle] = struct.unpack_from("<3f4f", data, name_end + 3)
            at = name_end + 1 + 2 + 12 + 16 + (12 if length > BONE_WITHOUT_SCALE else 0)
            kept.append(data[start:at])
        elif cid == BONE_PARENT:
            (child,) = struct.unpack_from("<H", data, at)
            children.add(child)
            at += 4
            kept.append(data[start:at])
        elif cid == BLEND_MODE:
            at += 2
            kept.append(data[start:at])
        elif cid == ANIMATION:
            end = start + length
            name_end = string_end(data, at)
            clips[data[at:name_end].decode("utf-8")] = (data[start:end], name_end - start)
            at = end
        elif cid == ANIMATION_LINK:
            at = string_end(data, at) + 1 + 4
        else:
            raise SystemExit(f"{source}: unexpected chunk 0x{cid:04X} at {start}")

    missing = sorted({old for old, _, _, _ in wanted if old not in clips})
    if missing:
        raise SystemExit(f"{source}: no clip {', '.join(missing)}")
    roots = handles - children
    out = []
    for old, new, offset, turn in wanted:
        chunk, name_end = clips[old]
        chunk = turned(chunk, name_end, roots, binds, turn)
        out.append(rename(moved(chunk, name_end, roots, offset), name_end, new))
    return b"".join(kept + out)


def moved(chunk, name_end, roots, offset):
    """The animation chunk with offset added to every key of the root bones' tracks."""
    if offset == (0.0, 0.0, 0.0):
        return chunk
    data = bytearray(chunk)
    at = name_end + 1 + 4
    while at < len(data):
        cid, length = struct.unpack_from("<HI", data, at)
        if cid == BASE_INFO:
            at += length
            continue
        if cid != TRACK:
            raise SystemExit(f"unexpected chunk 0x{cid:04X} in an animation")
        (bone,) = struct.unpack_from("<H", data, at + CHUNK)
        key = at + CHUNK + 2
        at += length
        while key < at:
            kid, klength = struct.unpack_from("<HI", data, key)
            if kid != KEY_FRAME:
                raise SystemExit(f"unexpected chunk 0x{kid:04X} in a track")
            if bone in roots:
                spot = key + CHUNK + 4 + 16
                x, y, z = struct.unpack_from("<3f", data, spot)
                struct.pack_into("<3f", data, spot, x + offset[0], y + offset[1], z + offset[2])
            key += klength
    return bytes(data)


def root_keys(data, name_end, roots):
    """The offsets of each root bone key's rotation (x, y, z, w after the time) in an animation chunk, with the bone."""
    at = name_end + 1 + 4
    while at < len(data):
        cid, length = struct.unpack_from("<HI", data, at)
        if cid == BASE_INFO:
            at += length
            continue
        (bone,) = struct.unpack_from("<H", data, at + CHUNK)
        key = at + CHUNK + 2
        at += length
        while key < at:
            _, klength = struct.unpack_from("<HI", data, key)
            if bone in roots:
                yield bone, key + CHUNK + 4
            key += klength


def qmul(a, b):
    """Hamilton product of (w, x, y, z) quaternions: b first, then a."""
    aw, ax, ay, az = a
    bw, bx, by, bz = b
    return (aw * bw - ax * bx - ay * by - az * bz, aw * bx + ax * bw + ay * bz - az * by,
            aw * by - ax * bz + ay * bw + az * bx, aw * bz + ax * by - ay * bx + az * bw)


def qrot(q, v):
    """v turned by q."""
    w, x, y, z = qmul(qmul(q, (0.0, *v)), (q[0], -q[1], -q[2], -q[3]))
    return (x, y, z)


def axis(degrees, x, y, z):
    half = math.radians(degrees) / 2
    return (math.cos(half), x * math.sin(half), y * math.sin(half), z * math.sin(half))


def turned(chunk, name_end, roots, binds, turn):
    """The animation chunk with its root bones turned by (yaw, roll) degrees about the pivot (module doc)."""
    if turn == (0.0, 0.0):
        return chunk
    data = bytearray(chunk)
    keys = list(root_keys(data, name_end, roots))
    places = []
    for bone, spot in keys:
        bind = binds[bone]
        t = struct.unpack_from("<3f", data, spot + 16)
        places.append(tuple(bind[i] + t[i] for i in range(3)))
    mean = tuple(sum(p[i] for p in places) / len(places) for i in range(3))
    pivot = (mean[0], mean[1], mean[2] - 3.5)
    q = qmul(axis(turn[0], 0, 1, 0), axis(turn[1], 0, 0, 1))
    for (bone, spot), place in zip(keys, places):
        bind = binds[bone]
        # Ogre's serializer stores quaternions as x, y, z, w; the root's rotation in the model is bind * key.
        bind_q = (bind[6], bind[3], bind[4], bind[5])
        kx, ky, kz, kw = struct.unpack_from("<4f", data, spot)
        key_q = (kw, kx, ky, kz)
        inverse = (bind_q[0], -bind_q[1], -bind_q[2], -bind_q[3])
        new_key = qmul(inverse, qmul(q, qmul(bind_q, key_q)))
        rel = qrot(q, tuple(place[i] - pivot[i] for i in range(3)))
        new_place = tuple(pivot[i] + rel[i] for i in range(3))
        struct.pack_into("<4f", data, spot, new_key[1], new_key[2], new_key[3], new_key[0])
        struct.pack_into("<3f", data, spot + 16, *(new_place[i] - bind[i] for i in range(3)))
    return bytes(data)


def rename(chunk, name_end, new):
    """The animation chunk with its name replaced and its length fixed."""
    body = new.encode("utf-8") + chunk[name_end:]
    return struct.pack("<HI", ANIMATION, CHUNK + len(body)) + body


def parse(pair):
    """old=new[@dx,dy,dz][^yaw,roll] as (old, new, offset, turn)."""
    old, rest = pair.split("=", 1)
    rest, _, turned = rest.partition("^")
    new, _, at = rest.partition("@")
    offset = tuple(float(v) for v in at.split(",")) if at else (0.0, 0.0, 0.0)
    turn = tuple(float(v) for v in turned.split(",")) if turned else (0.0, 0.0)
    if len(offset) != 3 or len(turn) != 2:
        raise SystemExit(f"{pair}: the offset needs three numbers and the turn two")
    return old, new, offset, turn


def main(argv):
    if len(argv) < 4:
        raise SystemExit(__doc__)
    wanted = [parse(pair) for pair in argv[3:]]
    out = copy(argv[1], wanted)
    with open(argv[2], "wb") as f:
        f.write(out)
    print(f"{argv[2]}: {len(wanted)} clips, {len(out)} bytes")


if __name__ == "__main__":
    main(sys.argv)
