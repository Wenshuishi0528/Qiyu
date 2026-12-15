# Dorsal hook, lower ridge and keratin skin.
def mandible(name,origin,rows):
 m=Mesh(name,origin,head)
 def ring(u,v):
  a=(u-.5)*tau;y,z,w,d=spline([r[:4] for r in rows],v*(len(rows)-1))
  t=v*(len(rows)-1);i=min(int(t),len(rows)-2)
  col=rgb(rows[i][-1]).lerp(rgb(rows[i+1][-1]),t-i)
  gain=.98+.075*cos(a)+.028*sin(6*a+v)+.021*sin(29*a+v*8)
  return V((sin(a)*w,y,z+cos(a)*d)),col*gain
 m.grid(56,32,ring,skin,False,True)
 return m
def basis(n):
 n=n.normalized();r=Y.cross(n).normalized();v=n.cross(r);return n,r,v
def ellipse(m,org,n,radius,height,c,mat,n1=20,n2=5,aspect=1):
 n,r,b=basis(n)
 def part(u,v):
  a=tau*u;t=.0005+.9995*v
  p=org+radius*t*(cos(a)*r+sin(a)*b*aspect)+n*(height*(1-t*t))
  return p,c
 m.grid(n1,n2,part,mat,True,True)
p=P/(prefix+'bill.py')
exec(compile(p.read_text('utf8'),str(p),'exec'))
orbit=Mesh("Gaze",head.o,head);lids=Mesh("Lids",head.o,head,'Blink')
for s in (-1,1):
 n=V((s*.60,.44,.68)).normalized();base=V((s*.076,1.355,.796))
 for radius,off,col,ht in [(.041,-.006,'736A67',.014),(.026,.004,'908178',.006),(.018,.008,'665650',.004),(.013,.012,'261F20',.003)]:
  if not love:ellipse(bill,base+n*off,n,radius,ht,rgb(col),skin,aspect=.73)
 # Curved cornea and concentric iris.
 org,n=surface(.5+s*(1.106 if love else 1.115)/tau,.737 if love else .741)
 n,r,b=basis(n);org+=n*.0005
 orbit.zoom=lids.zoom=(org,.552 if love else .805)
 def disc(rad):
  return .031*(1-(rad/.056)**2)
 def lens(u,v):
  a=tau*u;rad=.00005+.052*v
  col=rgb('100E11')
  if v>.695:
   col=rgb('2C1E17').lerp(rgb('4F3223'),.31*(sin(63*a+4*v)+1)*.5+.18*sin(19*a+13*v))
   if v>.92:col=rgb('191413')
  p=org+n*disc(rad)+rad*(r*cos(a)+b*sin(a))
  return p,col
 orbit.grid(80,22,lens,eye,True,True)
 # Eye rim with lid folds.
 steps=[(.050,.009,'322B25'),(.053,.010,'52443D'),(.054,.011,'B6A184'),(.055,.01,'B9A689'),(.056,.006,'816B54'),(.058,.006,'CABDA1'),(.062,.004,'D6C59D'),(.069,-.015,'CDA65F')]
 if love:steps=[(.050,.009,'50433D'),(.052,.010,'958279'),(.053,.011,'DFC8BD'),(.054,.01,'EEE2D8'),(.055,.006,'BF9890'),(.057,.006,'E2C1B5'),(.061,.004,'EBD0B9'),(.067,-.018,'DF916C')]
 def outer(u,v):
  a=u*tau;rad,dep,clr=steps[round(v*(len(steps)-1))]
  t=.0012*sin(17*a+v)+.0016*cos(5*a)
  return org+n*(dep+t)+rad*(r*cos(a)+.962*b*sin(a)),rgb(clr)*(.925+.065*sin(29*a))
 orbit.grid(72,len(steps)-1,outer,derm,True,True)
 # A small softbox reflection remains visible if the scene has no HDR environment.
 for du,dv,rad,color in [(.012*s,.021,.007,'FBF6E6'),(.025*s,.0138,.0035,'D8DBDA'),(-.015*s,-.029,.0029,'79777A')]:
  ctr=org+r*du+b*dv+n*(disc(sqrt(du*du+dv*dv))+.0007)
  nn=(n+r*du*19+b*dv*19).normalized()
  ellipse(orbit,ctr,nn,rad,.0013,rgb(color),eye,16,3)
 for side in (-1,1):
  def lid(u,v):
   x=(u-.5)*.111;radius=sqrt(.056**2-x*x)
   y=side*radius*(1-v)-.0046*v
   boundary=org+r*x+b*side*radius+n*.006
   closed=org+r*x+b*y+n*(.034*(1-(x*x+y*y)/(.056**2))+.007+v*.0025)
   tint=rgb('D0B5A9' if love else 'B6A087')*(.965+.06*sin(33*u)-v*.105) if v<.96 else rgb('685244')
   return boundary-n*.004*v,tint,(u,v),closed
  lids.grid(32,11,lid,derm,side>0)
Group('BeakTip',(0,.714,.581) if love else (0,1.148,.835),bill.finish());jaw.finish();orbit.finish();lids.finish()

