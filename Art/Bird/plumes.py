"""Folded and deployed vanes. Every flight feather shares one topology between poses."""
def plume(m,points,normal,col,width,cam=.012,tip=.86,res=14,target=None,w2=None,ax=None,nu=6,tipColor=None,pattern=None):
 # Each shaft has two vanes of slightly unequal breadth. Camber bends toward observer.
 color=rgb(col)*rnd.uniform(.943,1.048) if isinstance(col,str) else col
 asym=rnd.uniform(-.16,.16)
 def frame(ctrl,up,t,direction=None):
  p=bez(ctrl,t)
  a=(bez(ctrl,t+.001)-bez(ctrl,t-.001)).normalized()
  u=a.cross(up).normalized() if direction==None else direction.normalized()
  return p,u,u.cross(a).normalized()
 def param(u,v):
  if u==0:
   param.row=frame(points,normal,v,ax)
   if target:param.end=frame(target,Y,v)
  d=u*2-1
  t=.023+.977*(1-(1-.001)*v**(1/(1-tip)))**.61
  t*=.38+.62*smooth(v*4)
  cross=d*t*(1+asym*d)
  curl=(.56-d*d)*cam*t
  p,x,n=param.row
  end=None
  if target:
   b,w,o=param.end
   end=b+w*(cross*(w2 or width))+o*curl
  # Faint edge translucency is baked as an increase in diffuse reflectance.
  tint=color*(.96+.095*d*d+.056*v-.15*(1-v)**5)
  if pattern:tint=pattern(tint,v,d)
  if tipColor:tint=tint.lerp(tipColor,smooth((v-.46)*1.98))
  return p+x*(cross*width)+n*curl,tint,(u,v),end
 m.grid(nu,res,param,vane)
