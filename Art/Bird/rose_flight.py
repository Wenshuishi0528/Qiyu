# Short fan-shaped tail, lateral red panels and subterminal bands.
tail=Mesh('Tail',(0,.272,-.311),body,'Fan')
for s in (-1,1):
 for i in reversed(range(6)):
  t=i/5;r=.012+i*.010
  h=.003*(s-1)-.0045*i
  q=[(r*s,.286+h,-.322),((r+.034)*s,.196+h,-.435),((r+.023)*s,.013+h+.041*t,-.63+.052*t),((r-.006*t)*s,-.094+h+.112*t,-.777+.093*t)]
  z=[q[0],((r+.067*t)*s,.204+h,-.435),((r+.116*t)*s,.027+h+.084*t,-.649+.059*t),((r+.188*t)*s,-.067+h+.142*t,-.755+.111*t)]
  def colors(c,v,d):
   if i>0:
    c=c.lerp(rgb('212733'),smooth((.43-v)*19))
    c=c.lerp(rgb('DF4231'),smooth((v-.414)*20)*smooth((.765-v)*24))
    c=c.lerp(rgb('222939'),smooth((v-.704)*22)*smooth((.846-v)*20))
   return c.lerp(rgb('43A2A6'),smooth((v-.938)*16))
  plume(tail,q,Y,['519D4A','499F49','51A14C','5E9E53','5EAF54','599C55'][i],.047 if i==0 else .035,.007,.91,24,z,.053,nu=8,pattern=colors)
# The blue upper tail coverts continue the rump and hide the bases of the tail.
for i in range(9):
 r=(i-4)/4
 q=[(.101*r,.319,-.327),(.131*r,.253,-.441),(.118*r,.125,-.514),(.097*r,.055-.013*abs(r),-.618+.068*abs(r))]
 z=[q[0],(.156*r,.234,-.426),(.182*r,.139,-.54),(.197*r,.098,-.619+.136*abs(r))]
 plume(tail,q,Y,['1897DE','19A3E2','188DC9','179DE5'][i%4],.033,.009,.82,16,z,.043)
Group('TailTip',(0,-.094,-.777),tail.finish())
# The compact fold lies just above the upper tail coverts. Units here are
# normalized to the shoulder span. Wings share parametric flight surfaces.
outline=[
 (.412,.895,.007,.179,.019),(.342,.872,.151,.199,.093),
 (.204,.832,.246,.191,.176),(.064,.757,.284,.173,.211),
 (-.094,.662,.289,.151,.22),(-.226,.578,.275,.148,.191),
 (-.377,.493,.235,.14,.154),(-.506,.405,.189,.133,.132),
 (-.634,.317,.141,.112,.123),(-.789,.216,.109,.091,.086),
 (-.935,.118,.059,.067,.046),(-1.043,.036,.011,.048,.01)]

