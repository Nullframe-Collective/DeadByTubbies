"""Original killer sculpts, with weighted joint loops and a Unity humanoid skeleton."""

import math
from functools import partial

import bpy
from mathutils import Vector

from meshkit import (
    AMBER, BLUE, BONE, CERAMIC, CHITIN, CLOTH, IRON, LEATHER, OCHRE,
    PLUSH, SCALES, SCREEN, STAIN, STEEL, TEAL, Asset,
)


def w(name):
    return {name: 1.0}


def mix(a, b, amount=.5):
    return {a: 1-amount, b: amount}


def smooth(a, b, value):
    t = max(0.0, min(1.0, (value - a) / (b - a)))
    return t * t * (3 - 2 * t)


def blend(base, extra):
    total = sum(extra.values())
    result = {name: value * (1 - total) for name, value in base.items()}
    for name, value in extra.items():
        if value > 1e-4:
            result[name] = result.get(name, 0) + value
    return {name: value for name, value in result.items() if value > 1e-5}


def joints(base):
    def weight(p):
        x, _, z = p
        side = "Left" if x > 0 else "Right"
        arm = smooth(.18, .31, abs(x)) * smooth(1.4, 1.56, z)
        leg = smooth(.05, .2, abs(x)) * (1 - smooth(.88, 1.02, z)) * .45
        extra = {side+"Shoulder": arm*.25, side+"UpperArm": arm*.75, side+"UpperLeg": leg}
        result = blend(base, extra)
        scale = sum(result.values())
        return {name: value/scale for name, value in result.items()}
    return weight


HEAD = ((0, -.028, 1.945), (.228, .201, .237), .08)


def face_y(x, z, offset):
    (cx, cy, cz), (rx, ry, rz), pear = HEAD
    h = max(-.999, min(.999, (z - cz) / rz))
    r = math.sqrt(1 - h * h) * (1 + pear * h)
    u = min(.995, abs(x - cx) / (rx * r))
    return cy - ry * r * math.sqrt(1 - u * u) - offset


def shell(p, outline, offset, depth, tile, weight, loops=4):
    n = len(outline)
    cx = sum(x for x, _ in outline) / n
    cz = sum(z for _, z in outline) / n
    rows = [[(x, face_y(x, z, offset - depth), z) for x, z in outline]]
    for k in range(loops):
        scale = 1 - k / loops
        rows.append([(cx + (x - cx) * scale, face_y(cx + (x - cx) * scale, cz + (z - cz) * scale, offset),
                      cz + (z - cz) * scale) for x, z in outline])
    orientation = sum(outline[i][0] * outline[(i + 1) % n][1] - outline[(i + 1) % n][0] * outline[i][1] for i in range(n))
    p.rings(rows, tile, smooth=True, weights=[weight] * len(rows), flat_caps=True, reverse=orientation < 0)


def skeleton(root, ground, alien):
    data = bpy.data.armatures.new("DBT Humanoid")
    rig = bpy.data.objects.new("Armature", data)
    bpy.context.collection.objects.link(rig)
    rig.parent = root
    rig.location = ground
    rig.show_in_front = True
    bpy.context.view_layer.objects.active = rig
    rig.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')

    def bone(name, a, b, parent=None):
        item = data.edit_bones.new(name)
        item.head, item.tail = a, b
        if parent:
            item.parent = data.edit_bones[parent]
            item.use_connect = (item.head-item.parent.tail).length < 0.0001
        item.align_roll(Vector((0,-1,0)))

    bone("Hips",(0,.028,.94),(0,.019,1.105))
    bone("Spine",(0,.019,1.105),(0,.01,1.326),"Hips")
    bone("Chest",(0,.01,1.326),(0,0,1.645),"Spine")
    bone("Neck",(0,0,1.645),(0,-.019,1.795),"Chest")
    bone("Head",(0,-.019,1.795),(0,-.035,2.09),"Neck")
    for side,sign in (("Left",1),("Right",-1)):
        def limb(label, a, b, parent):
            bone(side+label,(a[0]*sign,*a[1:]),(b[0]*sign,*b[1:]),parent)

        y_hand = -.006
        shoulder = (.269,0,1.631)
        elbow = (.606,-.008,1.631)
        wrist = (.896,y_hand,1.631)
        hand = (1.025,y_hand,1.631)
        limb("Shoulder",(.075,.006,1.623),shoulder,"Chest")
        limb("UpperArm",shoulder,elbow,side+"Shoulder")
        limb("LowerArm",elbow,wrist,side+"UpperArm")
        limb("Hand",wrist,hand,side+"LowerArm")
        for label,y,z in (("Index",-.06,1.633),("Middle",-.025,1.631),("Ring",.008,1.63),("Little",.039,1.624)):
            parent = side+"Hand"
            x = .995
            for step,suffix in enumerate(("Proximal","Intermediate","Distal")):
                length = (.045,.026,.02)[step] * (.85 if label == "Little" else 1)
                limb(label+suffix,(x,y,z),(x+length,y,z-.004),parent)
                x += length
                z -= .004
                parent = side+label+suffix
        for step,suffix in enumerate(("Proximal","Intermediate","Distal")):
            x, y = .934+step*.029, -.055-step*.025
            parent = side+"Hand" if step == 0 else side+"Thumb"+("Proximal","Intermediate")[step-1]
            limb("Thumb"+suffix,(x,y,1.61-step*.011),(x+.029,y-.025,1.599-step*.011),parent)
        knee_y, foot_y = (-.09,.015) if alien else (-.022,-.005)
        hip, knee, ankle, toe = (.151,.02,.943),(.172,knee_y,.535),(.177,foot_y,.14),(.18,-.177,.071)
        limb("UpperLeg",hip,knee,"Hips")
        limb("LowerLeg",knee,ankle,side+"UpperLeg")
        limb("Foot",ankle,toe,side+"LowerLeg")
        limb("Toes",toe,(.18,-.246,.062),side+"Foot")
    bpy.ops.object.mode_set(mode='OBJECT')
    rig.select_set(False)
    return rig


def torso(p, tile, heavy):
    s = 1.11 if heavy else 1.0
    profiles = (
        (.862,.111,.121,.035,w("Hips")), (.929,.262,.182,.033,w("Hips")),
        (1.078,.227,.174,.03,mix("Hips","Spine",.39)), (1.18,.205,.157,.015,w("Spine")),
        (1.269,.228,.152,.011,mix("Spine","Chest",.35)), (1.42,.27,.188,0,w("Chest")),
        (1.53,.3,.191,-.008,w("Chest")), (1.621,.262,.144,-.003,w("Chest")),
        (1.687,.19,.114,-.009,mix("Chest","Neck",.22)), (1.718,.126,.108,-.016,mix("Chest","Neck",.72)),
        (1.8,.094,.083,-.021,w("Neck"))
    )
    n=16
    rows = [[(rx*s*math.cos(j*math.tau/n), y+ry*s*math.sin(j*math.tau/n), z) for j in range(n)]
            for z,rx,ry,y,_ in profiles]
    p.rings(rows,tile,weights=[joints(weight) for *_,weight in profiles])


def limbs(p, tile, alien):
    for side,sign in (("Left",1),("Right",-1)):
        upper,lower,hand = (side+name for name in ("UpperArm","LowerArm","Hand"))
        thigh,calf,foot,toes = (side+name for name in ("UpperLeg","LowerLeg","Foot","Toes"))
        def tx(coords):
            return [(x*sign,y,z) for x,y,z in coords]

        def arm(coords,radius,material,weights,n=10,aspect=1):
            p.tube(tx(coords),radius,material,n,weights=weights,aspect=aspect)

        f = .96 if alien else .97
        radius = [r*f for r in (.1,.13,.134,.116,.095,.089,.093,.077,.066,.056)]
        arm([(.17,.0,1.631),(.269,.0,1.631),(.363,.0,1.631),(.482,-.006,1.631),(.56,-.009,1.631),
             (.606,-.008,1.631),(.658,-.006,1.631),(.773,-.006,1.631),(.854,-.006,1.631),(.922,-.006,1.631)],
            radius,tile,[mix("Chest",upper,.1),mix("Chest",upper,.5),w(upper),w(upper),mix(upper,lower,.15),mix(upper,lower),
                         mix(upper,lower,.83),w(lower),mix(lower,hand,.17),w(hand)],12,.89)
        p.ellipsoid((sign*.95,-.007,1.627),(.092,.076,.057),tile,10,6,w(hand))
        for label,y,z in (("Index",-.060,1.633),("Middle",-.025,1.631),("Ring",.008,1.63),("Little",.039,1.624)):
            tip = 1.078 if label != "Little" else 1.060
            arm([(.987,y,z),(1.032,y,z-.004),(tip,y,z-.010)],[.017,.014,.010],tile,
                [mix(hand,side+label+"Proximal",.5),w(side+label+"Proximal"),w(side+label+"Distal")],6)
            if alien:
                arm([(tip-.005,y,z-.01),(tip+.024,y,z-.017),(tip+.036,y,z-.036)],[.011,.008,.002],BONE,
                    [w(side+label+"Distal")]*3,5)
        arm([(.927,-.06,1.607),(.969,-.083,1.587),(1.003,-.105,1.579)],[.023,.018,.012],tile,
            [mix(hand,side+"ThumbProximal",.5),w(side+"ThumbIntermediate"),w(side+"ThumbDistal")],7)

        if alien:
            path = [(.155,.02,.995),(.159,-.005,.91),(.164,-.042,.81),(.171,-.081,.62),(.173,-.092,.534),(.174,-.02,.45),
                    (.177,.097,.29),(.178,.074,.217),(.177,.014,.134),(.18,-.094,.080)]
            r = [.1,.125,.131,.113,.090,.078,.085,.069,.06,.054]
        else:
            path = [(.149,.014,1.014),(.155,.005,.915),(.162,-.005,.817),(.168,-.016,.626),(.172,-.022,.535),(.173,-.01,.454),
                    (.174,.004,.35),(.175,-.004,.23),(.177,-.01,.135),(.18,-.067,.08)]
            r = [.11,.142,.153,.119,.103,.10,.106,.095,.074,.058]
        p.tube(tx(path),r,tile,12,weights=[mix("Hips",thigh,.15),mix("Hips",thigh,.7),w(thigh),mix(thigh,calf,.15),mix(thigh,calf),
                     mix(thigh,calf,.84),w(calf),w(calf),mix(calf,foot),w(foot)],aspect=.97)
        if alien:
            p.plate([(sign*(.174-.068),.26),(sign*.173,.395),(sign*(.174+.069),.32),
                     (sign*(.174+.044),.193),(sign*(.174-.04),.178)],-.072,.061,CHITIN,w(calf),.012)
            for i in range(3):
                x = .124 + i*.056
                arm([(x,-.054,.105),(x,-.15,.068),(x,-.239,.032),(x,-.26,.02)],
                    [.035,.032,.022,.005],BONE,[mix(foot,toes,.22),mix(foot,toes,.57),w(toes),w(toes)],7)
            p.ellipsoid((sign*.179,-.071,.072),(.096,.112,.068),CHITIN,11,6,w(foot))
        else:
            p.box((sign*.177,-.059,.035),(.272,.361,.070),IRON,.018,weight=w(foot))
            p.ellipsoid((sign*.177,-.082,.106),(.126,.179,.088),LEATHER,12,7,w(foot))
            p.tube(tx([(.177,-.006,.101),(.175,-.005,.238),(.174,.005,.269)]),[.117,.109,.102],LEATHER,12,
                   weights=[w(foot),mix(foot,calf),w(calf)])
            for z in (.166,.205,.233):
                p.box((sign*.176,-.104,z),(.111,.021,.011),CLOTH,weight=w(foot))


def tinky():
    a = Asset("killer_tinky")
    a.rig = partial(skeleton, alien=False)
    p = a.part("Suit")
    torso(p, PLUSH, True)
    limbs(p, PLUSH, False)
    head = w("Head")
    p.ellipsoid(HEAD[0],HEAD[1],PLUSH,16,9,head,pear=HEAD[2])
    for x,z in ((-.208,1.933),(.207,1.951)):
        p.ellipsoid((x,.024,z),(.057,.068,.098),PLUSH,9,5,head)
    mask = [(-.167,2.023),(-.147,2.106),(-.071,2.152),(.036,2.154),(.144,2.114),
            (.167,2.027),(.146,1.944),(.112,1.881),(.029,1.854),(-.064,1.864),(-.123,1.918)]
    shell(p,mask,.005,.03,LEATHER,head)
    inset = [(x*.94,1.998+(z-1.998)*.94) for x,z in mask]
    shell(p,inset,.016,.02,CERAMIC,head)
    shell(p,[(-.13,2.057),(-.064,2.073),(.019,2.059),(.131,2.047),(.112,2.014),(.032,2.008),
             (-.011,2.022),(-.098,2.022)],.021,.008,IRON,head,2)
    for x,z in ((-.074,2.046),(.069,2.037)):
        p.box((x,face_y(x,z,.025),z),(.032,.01,.009),AMBER,.002,weight=head)
    for x in (-.055,0,.055):
        p.box((x,face_y(x,1.935,.018),1.935),(.012,.011,.051),IRON,.002,.27,head)
    shell(p,[(.12,2.095),(.076,2.049),(.081,2.017),(.05,1.996),(.075,2.025),(.069,2.057)],.0215,.004,STAIN,head,2)
    for x,z in ((-.115,1.947),(.111,1.945),(-.074,2.111),(.073,2.111)):
        p.bolt(x,face_y(x,z,.014),z,.011,STEEL,.008,head)
    p.tube([(-.056,.025,2.108),(-.11,.026,2.215),(.015,.024,2.303),(.104,.025,2.197),
            (.047,.026,2.167),(-.018,.026,2.173)],[.022,.017,.014,.016,.017,.015],PLUSH,8,weights=[head]*6)
    p.tube([(.015,.023,2.304),(.002,.009,2.279)],.011,STEEL,7,weights=[head]*2)

    chest = w("Chest")
    spine = w("Spine")
    p.plate([(-.153,1.153),(.146,1.156),(.16,1.368),(.105,1.432),(-.128,1.408),(-.162,1.36)],
            -.145,.058,IRON,spine,.011)
    p.plate([(-.129,1.181),(.123,1.178),(.127,1.361),(.103,1.397),(-.114,1.382),(-.143,1.348)],
            -.178,.023,SCREEN,spine,.008)
    p.plate([(.126,1.178),(.024,1.278),(.066,1.285),(-.022,1.374),(.056,1.3),(.032,1.291),(.129,1.221)],
            -.193,.006,CERAMIC,spine)
    for x in (-.121,.121):
        p.bolt(x,-.178,1.173,.012,STEEL,.008,spine)
    for sign in (-1,1):
        p.plate([(sign*.109,1.712),(sign*.176,1.696),(sign*.249,1.388),(sign*.199,1.353),(sign*.189,1.416)],
                -.148,.04,CLOTH,chest,.009)
        p.bolt(sign*.179,-.176,1.547,.018,STEEL,.009,chest)
        p.plate([(sign*.16,1.58),(sign*.235,1.65),(sign*.285,1.605),(sign*.275,1.522),
                 (sign*.21,1.496)],.151,.043,LEATHER,chest,.008)
    p.box((0,-.142,1.089),(.447,.063,.074),CLOTH,.008,weight=w("Hips"))
    p.box((.082,-.182,1.086),(.081,.034,.054),STEEL,.008,weight=w("Hips"))
    p.plate([(-.187,1.456),(-.096,1.496),(-.126,1.481),(-.066,1.471),(-.114,1.45),(-.187,1.442)],
            -.196,.007,STAIN,chest)
    p.plate([(.008,1.012),(.072,1.061),(.138,1.028),(.076,.982),(.024,.961)],
            -.159,.014,STAIN,w("Hips"))
    a.marker("Grip_R",(-.981,-.039,1.608))
    return a


def predator():
    a = Asset("killer_predator")
    a.rig = partial(skeleton, alien=True)
    p = a.part("Hunter")
    torso(p, SCALES, False)
    limbs(p, SCALES, True)
    head = w("Head")
    p.ellipsoid((0,-.014,1.966),(.188,.163,.223),SCALES,14,8,head,pear=.13)
    p.plate([(-.155,2.104),(-.027,2.178),(.123,2.135),(.158,2.038),(.134,1.901),
             (.065,1.819),(-.048,1.821),(-.154,1.924),(-.175,2.022)],-.155,.096,CHITIN,head,.014)
    p.plate([(-.139,2.095),(-.023,2.163),(.018,2.103),(-.022,2.009),(-.042,1.893),
             (-.109,1.926),(-.154,1.979)],-.204,.056,TEAL,head,.014)
    p.plate([(.017,2.136),(.106,2.122),(.15,2.046),(.10,1.986),(.08,1.868),(-.032,1.85),
             (-.008,1.963),(.034,2.064)],-.201,.073,IRON,head,.016)
    p.plate([(-.12,2.047),(-.041,2.032),(-.056,2.011),(-.122,2.025)],-.24,.017,BLUE,head,.002)
    p.plate([(.049,2.04),(.114,2.066),(.123,2.046),(.058,2.022)],-.242,.012,BLUE,head)
    for sign in (-1,1):
        for i in range(3):
            y, z = -.179+i*.009,1.888+i*.027
            p.bolt(sign*.083,y,z,.012,STEEL,.009,head)
        for i in range(4):
            x = sign*(.115+.023*i)
            p.tube([(x,.102,2.106-i*.046),(x*1.23,.151,2.046-i*.032),
                    (x*1.46,.186,1.963-i*.051),(x*1.28,.206+i*.016,1.708-i*.027),
                    (x*.73,.19+i*.032,1.556-i*.018)], [.026,.026,.02,.014,.006],CHITIN,6,weights=[head]*5)
    chest = w("Chest")
    for x in (-1,1):
        p.plate([(x*.08,1.68),(x*.202,1.65),(x*.272,1.552),(x*.218,1.464),
                 (x*.075,1.428),(x*.017,1.527)],-.161,.099,TEAL,chest,.021)
        p.plate([(x*.108,1.629),(x*.217,1.581),(x*.194,1.489),(x*.083,1.462),(x*.044,1.521)],
                -.218,.022,CHITIN,chest,.007)
        p.bolt(x*.14,-.227,1.517,.021,STEEL,.009,chest)
    p.box((0,-.199,1.58),(.047,.055,.164),IRON,.009,weight=chest)
    p.box((0,-.229,1.582),(.022,.013,.071),BLUE,.004,weight=chest)
    p.plate([(.201,1.679),(.257,1.775),(.386,1.761),(.425,1.694),(.385,1.592),
             (.286,1.626)],-.034,.236,CHITIN,w("LeftShoulder"),.021)
    p.plate([(.267,1.752),(.302,1.792),(.382,1.786),(.411,1.736),(.343,1.683),(.28,1.696)],-.114,.095,
            TEAL,w("LeftShoulder"),.011)
    p.box((.297,.066,1.748),(.16,.14,.069),IRON,.016,weight=w("LeftShoulder"))
    p.plate([(-.219,1.684),(-.281,1.742),(-.355,1.73),(-.39,1.674),(-.365,1.609),
             (-.257,1.59)],-.011,.172,CHITIN,w("RightShoulder"),.019)
    for sign,side in ((1,"Left"),(-1,"Right")):
        weight = w(side+"LowerArm")
        p.plate([(sign*.685,1.674),(sign*.765,1.728),(sign*.874,1.687),(sign*.881,1.597),
                 (sign*.752,1.551),(sign*.681,1.597)],-.012,.156,CHITIN,weight,.021)
        p.box((sign*.792,-.106,1.647),(.077,.032,.053),TEAL,.01,weight=weight)
        p.box((sign*.159,-.126,.996),(.143,.072,.232),CLOTH,.018,.16*sign,w("Hips"))
        p.plate([(sign*.105,.76),(sign*.208,.806),(sign*.263,.736),(sign*.212,.635),(sign*.127,.648)],
                -.177,.076,CHITIN,w(side+"UpperLeg"),.014)
    for j in range(5):
        for direction in (-1,1):
            x = -.187 + j*.083
            points = [(x,-.172,1.339),(x+direction*.045,-.173,1.279),(x+direction*.097,-.161,1.202),
                      (x+direction*.133,-.16,1.133)]
            if all(abs(point[0]) < .22 for point in points):
                p.tube(points,.005,CLOTH,4,weights=[w("Spine")]*4)
    p.box((0,-.161,1.08),(.438,.043,.061),LEATHER,.01,weight=w("Hips"))
    p.box((0,-.188,1.078),(.084,.025,.052),TEAL,.01,weight=w("Hips"))
    a.marker("Wrist_R",(-.845,-.081,1.629))
    a.marker("ShoulderMount_L",(.311,.065,1.784))
    return a


BUILDERS = (tinky, predator)
