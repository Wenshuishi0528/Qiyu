def wing(s):
 m=Mesh('WingP' if s>0 else 'WingN',(s*.155,.624,.143) if love else (s*.235,.99,.23),body,'Spread')
 if love:m.wingscale=.634
 def wrap(t,k,h=0):
  z,y,r,x,w=spline([r[:4] for r in outline],11*t).to_tuple()+(spline([(r[4],0) for r in outline],11*t).x,)
  a=(k-.5)*2.80
  return V((s*(x+w*cos(a)+h-.072*smooth((k-.68)*3.1)),y+(r+h)*sin(a),z))
 def frame(q,k,r=.0):
  return V((s*(.149+q*(1.145+.034*cos(pi*k))),.946+.192*q+.049*sin(pi*k)+r,.267-.633*k-.114*q+.121*sin(pi*q)))
 def mantle(u,v):
  t=.031+(.497+.051*sin(pi*u))*v
  return wrap(t,.02+.956*u,-.032-.029*v),rgb('4C8833' if love else '777881')*(.9+.14*cos(pi*u)),(u,v),frame(1.018-1.005*u,.038+.81*v,-.018)
 m.grid(23,29,mantle,vane)
 def feather(a,b,p,q,h,r,r2,c,tip=.86,count=15):
  t0,k0=a;t1,k1=b
  path=[wrap(t0+(t1-t0)*j/4,k0+(k1-k0)*j/4,h+.005*sin(pi*j/4)) for j in range(5)]
  d=q-p;ext=[p,p+d*.42+V((.018*s,.023,.021)),q-d*.28+V((.017*s,.028,.011)),q]
  ang=(k1-.5)*1.62
  n=V((s*cos(ang),sin(ang),-.41*sin(ang)))
  plume(m,path,n,c,r,.012,tip,count,ext,r2)
 # Primaries indexed from the outside inward.
 for i in range(10):
  t=i/9
  q=V((s*(2.026+.089*sin(3.4*t)-.554*t*t),1.192-.136*t-.067*t*t,.153-.953*t+.056*t*t))
  p=frame(.965-.236*t,.106+.396*t,-.026+i*.002)
  feather((.19+.071*t,.10+.471*t),(.992-.302*t*t-.067*(1-t)**6,.218+.533*t),p,q,-.023+.0031*i,.064,.098,(['404540','464B47','54554E','525C5C'] if love else ['63646D','61646D','60626B','67696F'])[i%4],.754,21)
 # Inner secondaries graduate towards the back.
 for i in range(10):
  t=(i+.5)/10
  q=V((s*(1.463-1.184*t),1.007-.083*t,-.731-.106*sin(pi*t)+.16*t))
  p=frame(.729-.648*t,.497,.001)
  feather((.174,.347+.527*t),(.752-.206*t,.436+.494*t),p,q,.004+.0018*i,.061,.116,('446C53' if i<6 else '4D7A40') if love else '75777D',.853)
 # Greater coverts define the species' broad white wing panel.
 for row,(begin,end,h,number) in enumerate([(.195,.577,.032,14),(.136,.448,.036,12),(.081,.329,.039,11),(.038,.232,.04,10),(.021,.149,.036,8)]):
  for i in range(number):
   t=(i+.5)/number
   k=.053+.889*t
   tint=['817F81','757478','7B797C','828183'][i%4]
   if .062<t<[.587,.543,.447,.327,.185][row]:tint='FFFEFC'
   if row==0 and .59<t<.665:tint='B7B8BB'
   if love:tint=(['448331','528C32','588F34','659836','64A032'] if t<.73 else ['397A36','4A8137','538B39','549135','639638'])[row]
   close=end-.147*abs(t-.40)**1.88-.018*t+rnd.uniform(-.013,.013)
   p=frame(.977-.951*t,.318-.058*row,.009+row*.002)
   rr=.049+.055*abs(t-.48)
   q=V((p.x+s*(rr+(.394-.049*row)*(1-t)**3),p.y-.031+.014*row,p.z-(.509-.082*row)*(.772+.33*t)))
   feather((begin,k*.81+.083),(close,k),p,q,h+.0019*sin(i),.049-(row*.002),.087,tint,.84,12)
 # A short scapular tract bridges the primaries and upper back.
 for i in range(4):
  k=.835+i*.044
  t=.452+i*.028
  a=wrap(.102+i*.016,.733+.042*i,-.028)
  b=wrap(.21+i*.015,k,.019)
  c=wrap(t*.84,k,.022)
  d=wrap(t,k-.032,.021)
  for pt in (a,b,c,d):pt.x=s*max(.012,pt.x*s)
  n=V((s*(.46-.095*i),.8,-.434)).normalized()
  p=frame(.286-.036*i,.114,.002)
  q=frame(.316-.046*i,.692+.023*i,.008)
  ext=[p,p.lerp(q,.4)+Y*.052,p.lerp(q,.7)+Y*.04,q]
  plume(m,[a,b,c,d],n,('618F3C' if love else '7B797B'),.053,.011,.84,14,ext,.057)
 return m.finish()
wing(1);wing(-1)

