"""Oblique elliptical sections describe one continuous body, neck, chin, mask
and crown. The secondary UV channel carries a geometric field for retargeting
the neck. Tufts are sampled in the same field as their host, including motion.
"""
def coat(n=1536):
 # Make a continuous colour field around the whole neck, cheek and shoulder.
 c=noise(n,1104);f=noise(n,1152,True)
 out=np.concatenate([c,f[208:]],axis=0)
 v,u=np.mgrid[0:208,0:n].astype('f');u/=n;v/=208
 a=np.abs((u-.5)*tau)
 t=np.clip(v*2.05-.875+.29*np.cos(a)+.09*wave(u,v,282,11)+.072*wave(u,v,71,4),0,1)
 t=(t*t*(3-2*t))[:,:,None]
 out[-1152:-944]=c[-208:]*(1-t)+f[:208]*t
 return out
def shell(u,v):
 a=(u-.5)*tau
 k=v*(len(rings)-1)
 fy,fz,by,bz=spline(rim,k)
 x=spline(widths,k).x
 t=.5+.5*cos(a)
 return V((max(.0005,x)*sin(a),by+(fy-by)*t,bz+(fz-bz)*t))
def surface(u,v):
 p=shell(u,v)
 n=((shell(u+.0005,v)-shell(u-.0005,v)).cross(shell(u,v+.0005)-shell(u,v-.0005))).normalized()
 return p,n
def mantle(material):
 m=Mesh('Plumage',body.o,body)
 m.grid(112,95,lambda u,v:(shell(u,v),(1,1,1),(u,v)),material)
 # Close each UV pole with an actual fan. This avoids a backlit pinhole.
 for v in (0,1):
  hub=len(m.v);ix=95*113*v
  p=(shell(0,v)+shell(.5,v))*.5
  m.put(p,(1,1,1),(.5,v))
  for i in range(112):
   tri=(ix+i,ix+i+1,hub)
   m.f.append(tri if v else tri[::-1]);m.slot.append(0)
 r=random.Random(20531)
 def tuft(u,v,du,dv,width,lift,extra=0):
  bend=r.uniform(-.008,.008)
  n=surface(u,v)[1]
  def strip(a,t):
   s=(u+du*t+bend*t*(1-t)+(a-.5)*width*(.029+1-t**2.6))
   y=v-dv*t
   p=shell(s,y)
   return p+n*((lift+.0021)*t**1.18-.0021)-Y*(extra*t*t),(1,1,1),(s,y)
  m.grid(1,3,strip,material,True)
 # Tiny filament ends. The throat and loral tracts use a denser and shorter taper.
 for i in range(1580):
  u=r.random();v=r.uniform(.133,.91)
  a=(u-.5)*tau
  if abs(abs(a)-1.03)<.36 and .627<v<.806:continue
  tuft(u,v,.011*sin(a)+r.uniform(-.007,.007),r.uniform(.022,.062),r.uniform(.001,.004),size*r.uniform(.001,.006))
 for i in range(408):
  u=r.uniform(.224,.776);v=r.uniform(.556,.661)
  tuft(u,v,.023*sin(tau*(u-.5))+r.uniform(-.005,.005),r.uniform(.024,.049),r.uniform(.001,.004),size*r.uniform(.002,.007),size*r.uniform(.001,.006))
 for i in range(218):
  u=r.uniform(.393,.607);v=r.uniform(.62,.778)
  tuft(u,v,.03*sin(tau*(u-.5))+r.uniform(-.012,.012),r.uniform(.021,.05),r.uniform(.001,.005),size*r.uniform(.004,.013))
 return m.finish()
