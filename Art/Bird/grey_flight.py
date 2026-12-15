# Crown / forward tuft and gently reflexed, long, dark-edged filaments.
crest=Mesh('Crest',(0,1.555,.417),head)
for i in range(24):
 j=(i%7)-3
 r=j/3;k=(i//7)/3
 x=.021*j;z=.541-.097*k-.039*abs(r)+rnd.uniform(-.019,.016)
 ht=.349-.192*k-.136*abs(r)+rnd.uniform(-.037,.038)
 drag=.642-.246*k-.168*abs(r)+rnd.uniform(-.063,.031)
 tipz=z-drag
 side=r*.059+rnd.uniform(-.018,.018)
 path=[(x,1.499,z),(x,1.563+ht*.42,z-.05),(x+side*.39,1.547+ht*1.06,z-.201),(x+side*.80,1.548+ht*.64,tipz+.17),(x+side,1.55+ht,tipz)]
 clr=['FFE56E','FFDC57','F9D952','EBD271','D5BE6A','B0A073','928768']
 c=clr[min(6,max(0,round(3*k+1.4*abs(r)+rnd.uniform(-.6,.6))))]
 axis=(X+Y*(r*.59+rnd.uniform(-.42,.42)))
 plume(crest,path,Y,c,.017+.005*(1-k),.005,.41,22,ax=axis,tipColor=rgb(['656460','726C62','A59C78','DBCD7A'][i%4]))
for i in range(38):
 x=rnd.uniform(-.086,.086);t=abs(x)/.086
 z=rnd.uniform(.512,.615)-.074*t
 y=1.538-.025*t+rnd.uniform(-.012,.021)
 p=[(x,y-.044,z),(x,y+.068,z-.048),(x*1.13,y+.135,z-.099),(x*1.23,y+.164-.084*t+rnd.uniform(-.063,.035),z-rnd.uniform(.16,.27))]
 plume(crest,p,Y,['F9DE69','FDE675','F7DB6A'][i%3],rnd.uniform(.003,.014),.003,.34,8,ax=X+Y*rnd.uniform(-1,1),nu=3)
crest.finish()
# Graduated, narrow rectrices, radiating independently about the rump.
tail=Mesh('Tail',(0,.48,-.50),body,'Fan')
for s in (-1,1):
 for i in reversed(range(6)):
  t=i/5;r=.022+i*.021
  h=.005*(s-1)-.015*i
  q=[(r*s,.49+h,-.44),((r+.041)*s,.257+h,-.86),((r+.012)*s,-.222+h+t*.126,-1.431+t*.21),((r-.012*t)*s,-.578+h+.457*t,-1.985+.592*t)]
  z=[q[0],((r+.109*t)*s,.26+h,-.86),((r+.334*t)*s,-.181+h+t*.161,-1.483+t*.22),((r+.492*t)*s,-.485+h+.42*t,-1.975+.572*t)]
  plume(tail,q,Y,['62646C','62656E','62656E','63666D','656771','676B72'][i],.064,.012,.87,22,z,.094,nu=8)
# Overlapping rump coverts bridge the strongly graduated rectrices.
for i in range(13):
 r=(i-6)/6;t=abs(r)
 p=[(.147*r,.566-.083*t,-.392),(.197*r,.653-.104*t*t,-.554),(.166*r,.372-.079*t*t,-.745),(.126*r,.139+.033*t+.014*sin(5*i),-.93+.107*t+.027*cos(5*i))]
 q=[p[0],p[1],(.197*r,.371-.076*t,-.779),(.205*r,.141+.045*t,-.924+.122*t)]
 plume(tail,p,Y,['6D6B6A','6D6C6D','727171','747372'][i%4],.04,.006,.824,16,q,.051,tipColor=rgb('62646B'))
Group('TailTip',(0,-.578,-1.985),tail.finish())
# The folded mantle wraps the thorax. Dorsal coverts rotate outwards when deployed.
outline=[
 (.378,.927,.007,.181,.024),(.316,.898,.152,.187,.102),
 (.19,.835,.245,.189,.16),(.044,.76,.292,.161,.202),
 (-.117,.667,.309,.148,.205),(-.273,.558,.295,.148,.189),
 (-.448,.461,.259,.139,.158),(-.613,.349,.214,.115,.132),
 (-.779,.251,.167,.093,.122),(-.928,.139,.114,.078,.087),
 (-1.085,.038,.063,.061,.046),(-1.195,-.025,.013,.051,.01)]
