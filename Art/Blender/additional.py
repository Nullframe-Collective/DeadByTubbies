"""Secondary props and equippable meshes."""

import math
import random

from meshkit import (
    AMBER, BLUE, BONE, CERAMIC, CHITIN, CLOTH, CONCRETE, IRON, LEATHER, OCHRE, OLIVE,
    RED, SCREEN, STAIN, STEEL, TEAL, WOOD, Asset,
)
from industrial import warning


def pallet():
    a = Asset("pallet")
    p = a.part()
    rng = random.Random(27)
    for x in (-.48, -.01, .47):
        p.tube([(x,.029,.03),(x,.081,1.478)], .046, WOOD, 4, aspect=.59, smooth=False)
    for i in range(8):
        z = .086 + .189*i
        y = z*.037 - .025
        x0, x1 = (-.6 + rng.uniform(0, .024), .6-rng.uniform(0,.032))
        if i in (2,6):
            x1 -= .063
        w = rng.uniform(.118,.157)
        p.plate([(x0,z-w/2),(x1-.018,z-w/2-.008),(x1,z-w/2+.016),(x1-.012,z+w/2),
                 (x0+.021,z+w/2-.009),(x0,z+w/2-.031)], y, .061, WOOD, bevel=.01)
        for x in (-.478, -.014, .466):
            p.bolt(x,y-.033,z-.031,.009,IRON,.006)
            p.bolt(x+.028,y-.033,z+.032,.009,STEEL,.006)
        if i in (1,3,6):
            p.plate([(x1-.20,z+.012),(x1+.011,z+.007),(x1-.056,z+.021),(x1-.20,z+.016)],y-.034,.006,BONE)
    for z in (.265,.8,1.305):
        p.box((.01,.05+z*.037,z),(1.09,.045,.11),WOOD,.01)
    p.box((-.378,-.039,.51),(.16,.011,.071),OCHRE)
    return a


def window():
    a = Asset("window")
    p = a.part()
    rng = random.Random(115)
    brick_switch = (RED, RED, STAIN, RED, WOOD, STAIN)
    for row in range(13):
        zmin = row*.192+.004
        zmax = min((row+1)*.192-.004,2.5)
        z = (zmax+zmin)/2
        bands = [(-1.25,1.25)] if zmax <= .965 or zmin >= 1.92 else [(-1.25,-.607),(.607,1.25)]
        for left,right in bands:
            p.box(((left+right)/2,0,z), (right-left,.286,zmax-zmin+.006),CONCRETE)
            cursor = left + (.126 if row%2 else 0)
            for x0,x1 in zip([left]+[cursor+i*.315 for i in range(8) if left < cursor+i*.315 < right],
                             [cursor+i*.315 for i in range(8) if left < cursor+i*.315 < right]+[right]):
                if x1-x0 < .022:
                    continue
                width = x1-x0-.013
                bevel = .011 if rng.random() < .44 else 0
                p.box(((x0+x1)/2,rng.uniform(-.012,.012),z),(width,.31,zmax-zmin-.013),rng.choice(brick_switch),bevel)
    for x in (-.61,.61):
        p.box((x,-.01,1.448),(.052,.315,.99),WOOD,.012)
    for z in (.976,1.925):
        p.box((0,-.009,z),(1.27,.354,.070),STEEL,.014)
    p.box((0,-.018,.967),(1.31,.395,.048),CONCRETE,.017)
    p.plate([(-.575,1.016),(-.57,1.246),(-.467,1.110),(-.402,1.016)],-.076,.009,SCREEN,bevel=.003)
    p.plate([(.575,1.893),(.575,1.683),(.516,1.758),(.452,1.893)],-.076,.009,TEAL,bevel=.003)
    p.plate([(.53,1.022),(.58,1.144),(.58,1.022)],-.077,.010,SCREEN)
    a.marker("VaultCenter",(0,0,1.03))
    return a


def locker():
    a = Asset("locker")
    p = a.part()
    for x in (-.363,.363):
        p.box((x,0,1.016),(.064,.637,1.967),STEEL,.025)
        p.box((x,0,.048),(.083,.624,.096),IRON,.016)
    for z in (.112,1.971):
        p.box((0,0,z),(.771,.653,.086),STEEL,.021)
    p.box((0,.294,1.027),(.723,.082,1.841),OLIVE,.016)
    p.box((0,.016,1.758),(.677,.56,.043),IRON,.009)
    p.tube([(-.31,.048,1.686),(.31,.048,1.686)],.017,STEEL,8)
    for z in (.53,1.5):
        p.box((0,.236,z),(.665,.028,.09),IRON,.008)
    for z in (.39,1.505):
        p.tube([(-.369,-.338,z-.041),(-.369,-.338,z+.041)],.029,STEEL,9)
    d = a.part("LockerDoor",(-.365,-.338,0))
    for x in (-.319,.319):
        d.box((x,-.323,1.029),(.076,.088,1.824),IRON,.012)
    for z in (.137,1.921):
        d.box((0,-.327,z),(.628,.072,.081),IRON,.012)
    d.box((0,-.332,1.565),(.59,.071,.35),OLIVE,.022)
    d.box((0,-.332,.714),(.588,.071,1.062),OLIVE,.025)
    for x in (-.252,.252):
        d.box((x,-.33,1.307),(.085,.07,.183),OLIVE,.011)
    for i in range(4):
        d.box((0,-.349,1.239+i*.054),(.438,.068,.022),STEEL,.007)
    d.box((.239,-.385,.995),(.084,.039,.189),IRON,.01)
    d.tube([(.237,-.403,1.059),(.236,-.454,1.037),(.237,-.454,.956),(.237,-.403,.94)],.015,STEEL,7)
    d.box((-.163,-.384,1.607),(.145,.018,.067),OCHRE,.009)
    for x in (-.24,.22):
        d.bolt(x,-.372,1.497,.013)
    return a


def totem():
    a = Asset("totem")
    p = a.part()
    sticks = [(-.17,.102),(.13,.10),(.155,-.118),(-.14,-.14),(.03,.152)]
    for i,(x,y) in enumerate(sticks):
        p.tube([(x,y,.01),(x*.57,y*.52,.24),(-.015+i*.009,.015,.49+i*.021)],
               [.025,.023,.007],WOOD,7)
        p.tube([(x*.91,y*.96,.018),(x*.67,y*.71,.139),(x*.27,y*.35,.332)],[.018,.021,.013],BONE,7)
    for j in range(4):
        p.ring((0,.01,.393+j*.017),.078-j*.005,.008,LEATHER,sides=11,cross=5,squash=.83)
    p.ellipsoid((0,-.02,.493),(.086,.073,.095),BONE,14,8,pear=.2)
    p.plate([(-.062,.477),(-.058,.42),(-.029,.402),(.028,.402),(.057,.42),(.061,.477)],
            -.065,.052,BONE,bevel=.012)
    for x in (-.041,.041):
        p.ellipsoid((x,-.079,.502),(.025,.022,.026),IRON,10,6)
    p.plate([(-.012,.473),(.013,.473),(.009,.493),(-.005,.496)],-.092,.009,IRON)
    for x in (-.036,-.018,0,.018,.036):
        p.box((x,-.094,.438),(.004,.007,.022),IRON)
    for x,y,h in ((-.18,-.085,.145),(.145,-.172,.097),(.044,-.24,.078)):
        p.tube([(x,y,0),(x+.003,y,h*.75),(x-.003,y,h)], [.029,.024,.018],CERAMIC,10)
        p.tube([(x-.002,y,h),(x-.005,y,h+.014)],.003,IRON,5)
        p.ellipsoid((x-.004,y,h+.027),(.009,.007,.014),AMBER,7,5)
    return a


def chest():
    a = Asset("chest")
    p = a.part()
    p.box((0,.01,.052),(.986,.581,.10),WOOD,.023)
    for x in (-.465,.465):
        p.box((x,.014,.244),(.060,.577,.36),WOOD,.012)
    for y in (-.252,.262):
        for j in range(3):
            p.box((0,y,.105+j*.126),(.928,.076,.117),WOOD,.012)
    lid = a.part("ChestLid",(0,.279,.429))
    lid.box((0,.015,.454),(1.01,.604,.072),WOOD,.021)
    for i in range(5):
        y = -.231+i*.117
        lid.box((0,y,.493+(.035 if i in (1,2,3) else .011)),(.983,.113,.124),WOOD,.015)
    for x in (-.347,.347):
        p.box((x,-.301,.251),(.085,.039,.384),IRON,.009)
        lid.box((x,.012,.569),(.086,.512,.024),IRON,.008)
        lid.box((x,-.295,.494),(.086,.052,.121),IRON,.009)
        for z in (.144,.35):
            p.bolt(x,-.324,z,.013)
        lid.bolt(x,-.324,.477,.013)
        p.tube([(x-.049,.289,.431),(x+.05,.289,.431)],.028,STEEL,8)
    p.box((0,-.311,.389),(.141,.034,.14),STEEL,.015)
    lid.box((0,-.313,.476),(.095,.034,.065),IRON,.011)
    p.ring((0,-.347,.402),.041,.008,STEEL,(0,1,0),12,5,1.21)
    p.box((0,-.35,.352),(.082,.041,.07),OCHRE,.01)
    p.bolt(0,-.373,.352,.008,IRON,.005)
    return a


def hatch():
    a = Asset("hatch")
    p = a.part()
    n=28
    rings = [(r,z) for r,z in ((.533,0),(.596,0),(.60,.027),(.591,.137),(.572,.177),(.478,.177),(.468,.152),(.47,.043),(.533,0))]
    p.rings([[(r*math.cos(i*math.tau/n),r*math.sin(i*math.tau/n),z) for i in range(n)] for r,z in rings],
            CONCRETE,cap=False,smooth=False,reverse=True)
    for radius,z,tile in ((.493,.176,IRON),(.555,.171,STAIN)):
        p.ring((0,0,z),radius,.012,tile,sides=28,cross=5)
    for i in range(6):
        angle = i*math.tau/6
        x,y = .547*math.cos(angle),.547*math.sin(angle)
        p.tube([(x,y,.172),(x,y,.189)],.016,STEEL,6,smooth=False)
    p.tube([(-.161,.436,.186),(.161,.436,.186)],.042,STEEL,10)
    lid = a.part("HatchLid",(0,.436,.186))
    lid.tube([(0,0,.158),(0,0,.179),(0,0,.209),(0,0,.219)],[.466,.493,.493,.469],STEEL,28,smooth=False)
    lid.ring((0,0,.218),.38,.014,IRON,sides=27,cross=5)
    for x in (-.249,.249):
        lid.box((x,0,.222),(.048,.714,.024),IRON,.008)
    lid.tube([(-.092,-.252,.224),(-.092,-.278,.285),(.092,-.278,.285),(.092,-.252,.224)],.019,IRON,8)
    lid.box((.012,.115,.224),(.092,.079,.014),OCHRE,.004)
    a.marker("EscapeCenter",(0,0,.177))
    return a


def machete():
    a = Asset("killer_tinky_weapon")
    p = a.part()
    p.plate([(-.049,.179),(.057,.179),(.074,.268),(.059,.281),(.081,.32),(.102,.622),(.094,.702),
             (.062,.755),(-.016,.803),(-.052,.783),(-.053,.299)],0,.021,STEEL,bevel=.008)
    p.plate([(.052,.223),(.074,.269),(.059,.28),(.081,.321),(.103,.624),(.093,.704),(.063,.755),
             (-.016,.803),(.039,.729),(.05,.639),(.052,.427)],-.012,.006,STAIN)
    p.box((.002,0,.18),(.133,.049,.034),IRON,.009)
    p.tube([(0,0,0),(0,0,.016),(0,0,.151),(0,0,.179)],[.031,.037,.031,.035],LEATHER,11,aspect=.79)
    for i in range(8):
        z = .02+i*.018
        p.ring((0,0,z),.03,.004,CLOTH,sides=9,cross=4,squash=.79)
    p.box((.002,0,.01),(.073,.049,.020),STEEL,.006)
    a.marker("Grip",(0,0,.087))
    return a


def blades():
    a = Asset("killer_predator_weapon")
    p = a.part()
    p.box((0,0,.13),(.225,.131,.26),CHITIN,.029)
    for x in (-.071,.071):
        p.box((x,-.061,.179),(.044,.066,.216),TEAL,.012)
        outline = [(x-.04,.237),(x+.04,.237),(x+.043,.343),(x+.024,.36),(x+.038,.384),
                   (x+.02,.419),(x+.031,.436),(x+.015,.487),(x-.019,.566),(x-.032,.502),(x-.041,.335)]
        p.plate(outline,-.071,.023,STEEL,bevel=.007)
        p.plate([(x-.025,.353),(x-.001,.313),(x-.005,.465),(x-.019,.566)],-.085,.006,IRON)
    p.box((0,-.07,.158),(.071,.031,.096),TEAL,.012)
    p.box((0,-.089,.151),(.049,.016,.033),BLUE,.006)
    for z in (.06,.195):
        p.box((0,.041,z),(.24,.057,.052),CLOTH,.012)
    a.marker("Wrist",(0,.032,.12))
    return a


def cannon():
    a = Asset("killer_predator_cannon")
    p = a.part()
    p.box((0,.096,.035),(.208,.164,.07),CHITIN,.016)
    p.tube([(0,.093,.064),(0,.189,.143),(0,.127,.258)],.045,TEAL,9)
    for y,z in ((.183,.141),(.128,.246)):
        p.tube([(-.063,y,z),(.063,y,z)],.047,STEEL,10)
    p.box((0,.065,.291),(.245,.354,.126),IRON,.032)
    p.box((0,-.096,.294),(.219,.135,.159),TEAL,.025)
    for x in (-.064,.064):
        p.tube([(x,-.151,.294),(x,-.36,.294)],.037,IRON,10)
        p.tube([(x,-.308,.294),(x,-.395,.294)],.048,STEEL,10)
        p.tube([(x,-.392,.294),(x,-.398,.294)],.03,BLUE,10)
    for sign in (-1,1):
        for i in range(5):
            y = -.055+i*.042
            p.tube([(sign*.117,y,.254),(sign*.141,y,.269),(sign*.145,y,.307),
                    (sign*.125,y,.327)],.009,BLUE,7)
    p.box((0,.016,.378),(.133,.252,.056),TEAL,.017)
    a.marker("Mount",(0,.074,.034))
    return a


BUILDERS = (pallet, window, locker, totem, chest, hatch, machete, blades, cannon)
