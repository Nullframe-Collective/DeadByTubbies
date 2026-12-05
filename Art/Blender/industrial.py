"""Interactive industrial props for Dead By Tubbies."""

import math
import random

from meshkit import (
    AMBER, BLUE, CERAMIC, CHITIN, CLOTH, CONCRETE, IRON, LEATHER, OCHRE,
    OLIVE, RED, RED_LIGHT, SCREEN, STAIN, STEEL, WOOD, Asset,
)


def warning(part, x, y, z, radius):
    outline = [(x, z + radius), (x - radius, z - radius * .72), (x + radius, z - radius * .72)]
    part.plate(outline, y, .011, OCHRE)
    part.box((x, y - .008, z + radius * .05), (radius * .17, .006, radius * .64), IRON)
    part.box((x, y - .008, z - radius * .48), (radius * .17, .006, radius * .17), IRON)


def louver(part, x, y, z, width, count, step=.055):
    part.box((x, y+.004, z + step * (count - 1) / 2), (width+.04, .025, step * count+.02), IRON)
    for i in range(count):
        part.box((x, y-.013, z + step*i), (width, .031, step*.46), STEEL, .007)


def generator():
    a = Asset("generator")
    p = a.part()
    p.box((0, .005, .135), (1.24, .75, .18), OLIVE, .04)
    for x in (-.49, .49):
        p.box((x, .012, .041), (.17, .755, .082), IRON, .016)
    p.box((0, .315, .575), (1.19, .13, .81), OLIVE, .033)
    p.box((0, .002, .949), (1.24, .736, .183), OLIVE, .04)
    p.box((0, -.347, .884), (1.14, .087, .168), STEEL, .026)
    p.box((-.508, -.005, .555), (.22, .733, .72), OLIVE, .03)
    p.box((.508, -.005, .555), (.22, .733, .72), OLIVE, .03)
    p.box((0, .09, .552), (.82, .32, .695), IRON, .027)
    p.box((-.07, .004, .416), (.66, .43, .26), STEEL, .045)
    p.box((-.282, -.189, .504), (.225, .146, .127), IRON, .017)
    for x in (-.239, -.09, .066, .207):
        p.tube([(x, -.149, .429), (x, -.149, .585), (x+.009, -.147, .653)], .062, STEEL, 10)
        for z in (.482, .51, .541, .572):
            p.tube([(x, -.149, z), (x, -.149, z+.009)], .074, IRON, 8)
        p.tube([(x+.009, -.147, .645), (x+.009, -.147, .681)], .024, CERAMIC, 8)
    p.tube([(.263,.062,.324),(.264,-.179,.324)], .115, IRON, 15)
    p.ring((.263,-.19,.324), .077, .013, STEEL, (0,1,0), 15, 5)
    for i, tile in enumerate((RED, OCHRE, OLIVE, CLOTH, RED, STEEL, AMBER)):
        x = -.28 + i*.082
        p.tube([(x, -.09, .787), (x-.025, -.236, .766), (x+.045, -.274, .703),
                (x-.019, -.248, .627), (x+.008, -.204, .576)], .0086, tile, 5)
    # Bent service door, supported along the left jamb, with pressed cooling slots.
    p.plate([(-.606, .243), (-.397,.265), (-.474,.785), (-.601,.826), (-.641,.756)], -.352, .035, OLIVE, bevel=.009)
    for i in range(5):
        p.box((-.543 + .009*i, -.378, .427+i*.065), (.115, .019, .021), IRON)
    for x in (-.552, .552):
        for z in (.231, .78, .913):
            p.bolt(x,-.376,z,.022)
    p.box((.415, -.366, .55), (.082, .041, .227), IRON, .009)
    p.tube([(.429,-.391,.493),(.483,-.393,.493),(.503,-.393,.551),(.483,-.393,.603),(.429,-.391,.603)],
           .01, LEATHER, 6)
    p.tube([(.421,.194,.982),(.421,.194,1.1)], .047, IRON, 12)
    p.tube([(.421,.194,1.066),(.421,.194,1.098)], .058, STEEL, 12)
    p.tube([(.421,.194,1.098),(.421,.194,1.100)], .035, IRON, 10)
    p.tube([(-.416,.142,1.018),(-.416,.142,1.055)], .062, IRON, 12)
    p.box((.26, -.051, 1.041), (.20, .09, .007), STAIN)
    warning(p,.351,-.391,.897,.054)
    lamps = a.part("StatusLamps")
    for i in range(4):
        x = -.42 + .153*i
        p.bolt(x,-.385,.897,.034,IRON,.01)
        lamps.bolt(x,-.397,.897,.022,AMBER if i < 3 else RED_LIGHT,.006)
    a.marker("WorkLight", (0, -.63, 2.73))
    return a


def pole_light():
    a = Asset("generator_light")
    p = a.part()
    p.tube([(0,0,.011),(0,0,.25),(0,0,2.83)], [.099,.058,.041], STEEL, 10)
    p.tube([(0,0,0),(0,0,.057)], .121, IRON, 12)
    for z in (.34, 1.17, 2.42):
        p.tube([(0,0,z),(0,0,z+.036)], .065, IRON, 9)
    p.box((0,.053,1.31), (.119,.101,.17), OLIVE, .014)
    p.tube([(-.011,.075,.015),(-.035,.076,.79),(.02,.07,1.206),(.035,.061,1.411),
            (.006,.05,2.274),(.01,.064,2.75),(.042,-.1,2.87),(.014,-.203,2.86)], .011, CLOTH, 6)
    p.tube([(0,0,2.737),(0,-.064,2.901),(0,-.21,2.925)], .031, IRON, 9)
    p.tube([(0,-.238,2.743),(0,-.238,2.909),(0,-.238,2.99)], [.144,.172,.114], STEEL, 16)
    p.tube([(0,-.238,2.722),(0,-.238,2.757)], .132, IRON, 14)
    p.ring((0,-.238,2.702), .143,.012,IRON,sides=14)
    for i in range(6):
        ang = i * math.tau / 6
        v = (math.cos(ang), math.sin(ang))
        p.tube([(v[0]*.142,-.238+v[1]*.142,2.786),(v[0]*.16,-.238+v[1]*.16,2.736),
                (v[0]*.143,-.238+v[1]*.143,2.703)], .009, IRON, 5)
    light = a.part("FloodLens")
    light.tube([(0,-.238,2.713),(0,-.238,2.729)], .122, AMBER, 14)
    a.marker("LightOrigin", (0,-.238,2.69))
    return a


def hook():
    a = Asset("hook")
    p = a.part()
    p.box((0,.17,1.47),(.235,.225,2.94),WOOD,.034)
    for x in (-.104,.104):
        p.tube([(x,.075,.43),(x,.07,1.24),(x,.073,2.54)], .01, STAIN, 5)
    p.box((0,.16,.2),(.28,.259,.39),IRON,.018)
    p.box((0,.16,2.806),(.282,.255,.24),IRON,.019)
    p.box((0,-.137,2.886),(.207,.856,.19),WOOD,.026)
    p.box((0,-.465,2.885),(.223,.171,.224),STEEL,.021)
    p.tube([(0,.102,2.31),(0,-.4,2.806)], .061, IRON, 8)
    for z in (.142,.298,2.743,2.875):
        p.bolt(0,.033,z,.03)
    for j in range(4):
        coords = [(0.145*math.cos(t*math.tau/14),.165+.132*math.sin(t*math.tau/14),1.59+j*.038+t*.0017)
                  for t in range(15)]
        p.tube(coords,.022,LEATHER,7)
    p.tube([(.14,.17,1.75),(.19,.18,1.67),(.17,.177,1.51),(.2,.153,1.39)], [.033,.024,.014,.01], CLOTH,7)
    for i in range(4):
        p.ring((0,-.466,2.727-i*.085),.052,.012,IRON,(1,0,0) if i%2 else (0,1,0),12,5)
    barb = a.part("HookBarb", (0,-.467,2.45))
    barb.tube([(0,-.468,2.447), (0,-.449,2.333), (0,-.441,2.196), (0,-.479,2.098),
               (0,-.563,2.067), (0,-.662,2.106), (0,-.701,2.211), (0,-.693,2.283)],
              [.037,.04,.035,.037,.032,.027,.015,.004],STAIN,10,guide=(1,0,0))
    barb.tube([(0,-.467,2.432), (0,-.476,2.39)], .043, STEEL, 9)
    a.marker("Victim", (0,-.43,1.92))
    return a


def hook_entity():
    a = Asset("hook_entity")
    p = a.part()
    rng = random.Random(34)
    for i in range(7):
        t = i * math.tau/7 + (i%2)*.074
        x,y = math.cos(t),math.sin(t)
        height = rng.uniform(1.55,2.58)
        tip = [(x*1.33,y*1.33,.08),(x*1.37,y*1.37,height*.21),
               (x*1.10-y*.167,y*1.10+x*.167,height*.55),
               (x*.84-y*.27,y*.84+x*.27,height*.81),
               (x*.50-y*.23,y*.50+x*.23,height),(x*.22-y*.19,y*.22+x*.19,height*.98)]
        p.tube(tip,[.16,.134,.111,.073,.037,.006],CHITIN,10,aspect=.72,guide=(-y,x,0))
        p.ellipsoid((x*1.31,y*1.31,.112),(.17,.15,.112),CHITIN,9,5)
        p.tube([(x*1.34-y*.065,y*1.34+x*.065,.155),(x*1.38-y*.077,y*1.38+x*.077,height*.24),
                (x*1.12-y*.21,y*1.12+x*.21,height*.57),
                (x*.87-y*.301,y*.87+x*.301,height*.822)],
               [.019,.017,.011,.004],STAIN,6)
        p.tube([(x*1.38,y*1.38,.081),(x*1.23+y*.14,y*1.23-x*.14,.18),
                (x*1.03+y*.22,y*1.03-x*.22,.324),(x*.99+y*.24,y*.99-x*.24,.477)],
               [.055,.042,.029,.005],CHITIN,7)
    return a


def gate():
    a = Asset("exit_gate")
    p = a.part()
    for x in (-1.94,1.94):
        p.box((x,0,1.715),(.62,.66,3.43),CONCRETE,.054)
        p.box((x,0,.17),(.619,.67,.34),CONCRETE,.022)
        p.box((x,-.349,1.65),(.193,.065,3.04),IRON,.017)
        for j in range(6):
            z = .652+j*.155
            p.plate([(x-.092,z),(x+.092,z+.084),(x+.092,z+.151),(x-.092,z+.067)],-.388,.007,OCHRE)
        for z in (.25,1.83,2.93):
            p.bolt(x,-.39,z,.038)
    p.box((0,0,3.55),(4.50,.65,.50),CONCRETE,.05)
    p.box((0,-.338,3.38),(3.65,.135,.209),IRON,.021)
    p.box((0,-.429,3.32),(3.32,.092,.054),STEEL,.009)
    p.box((0,-.361,3.639),(.49,.153,.211),IRON,.023)
    lamp = a.part("WarningLens")
    lamp.box((0,-.447,3.64),(.348,.083,.106),RED_LIGHT,.024)
    for x in (-.12,0,.12):
        p.box((x,-.496,3.64),(.018,.023,.133),IRON)
    door = a.part("GateLeaf")
    door.box((0,-.14,1.63),(3.29,.226,3.18),STEEL,.035)
    for x in (-1.515,0,1.515):
        door.box((x,-.264,1.63),(.133,.083,3.105),IRON,.014)
    for z in (.197,1.12,2.97):
        door.box((0,-.265,z),(3.201,.086,.157),IRON,.014)
    for x in (-1.11,1.11):
        door.box((x,-.264,2.03),(.64,.064,1.45),STEEL,.02)
        door.box((x,-.278,2.86),(.37,.048,.12),STAIN,.01)
        for z in (.195,1.12,2.969):
            door.bolt(x,-.321,z,.030)
    for j in range(14):
        x = -1.51+j*.221
        door.plate([(x,.14),(x+.082,.14),(x+.185,.251),(x+.103,.251)],-.314,.006,OCHRE)
    a.marker("GateLightOrigin", (0,-.61,3.47))
    return a


def gate_switch():
    a = Asset("exit_switch")
    p = a.part()
    p.box((0,.072,.576),(.134,.145,1.15),IRON,.018)
    p.box((0,.07,.03),(.282,.213,.060),STEEL,.014)
    p.box((0,.056,1.257),(.381,.253,.59),STEEL,.039)
    p.box((0,-.101,1.265),(.335,.089,.491),IRON,.021)
    p.box((-.023,-.151,1.274),(.234,.048,.41),STEEL,.02)
    p.box((-.022,-.183,1.426),(.167,.028,.064),STAIN,.014)
    warning(p,-.023,-.184,1.267,.073)
    for x in (-.128,.094):
        for z in (1.101,1.451):
            p.bolt(x,-.177,z,.013)
    p.tube([(-.075,.066,1.075),(-.143,.032,.923),(-.175,.018,.599),
            (-.161,.048,.341),(-.245,.112,0)],.022,CLOTH,7)
    p.tube([(.061,.084,1.119),(.104,.096,.83),(.108,.084,.47),(.198,.072,0)],.024,LEATHER,7)
    pivot = (.197,-.033,1.27)
    p.tube([(.143,pivot[1],pivot[2]),(.232,pivot[1],pivot[2])],.066,IRON,12)
    lever = a.part("Lever",pivot)
    lever.tube([(pivot[0],pivot[1],pivot[2]),(.232,-.14,1.38),(.232,-.237,1.526)],.023,STEEL,8)
    lever.tube([(.167,-.246,1.546),(.3,-.246,1.546)],.037,RED,12)
    return a


def gate_lights():
    a = Asset("exit_lights")
    p = a.part()
    p.box((0,.024,.135),(.97,.137,.211),IRON,.021)
    for i,x in enumerate((-.32,0,.32),1):
        p.bolt(x,-.049,.145,.126,STEEL,.027)
        p.ring((x,-.126,.145),.116,.012,IRON,(0,1,0),14)
        for ang in (0,math.pi/3,2*math.pi/3):
            dx,dz = math.cos(ang)*.113,math.sin(ang)*.113
            p.tube([(x-dx,-.134,.145-dz),(x,-.167,.145),(x+dx,-.134,.145+dz)],.008,IRON,6)
        a.part("Lamp_" + str(i)).bolt(x,-.111,.145,.100,RED_LIGHT,.02)
    for x in (-.452,.452):
        p.bolt(x,-.056,.146,.021)
    p.box((0,.028,.019),(.235,.126,.038),STEEL)
    return a


BUILDERS = (generator, pole_light, hook, hook_entity, gate, gate_switch, gate_lights)
