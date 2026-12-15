"""Wild-type adult Agapornis roseicollis. The narrow ivory rim differs
from the broader exposed orbital rings of several other lovebird species.
"""
def peach(n=1536,h=1664):
 v,u=np.mgrid[0:h,0:n].astype('f');u/=n;v/=h
 a=np.abs((u-.5)*tau)
 def step(t):
  t=np.clip(t,0,1);return t*t*(3-2*t)
 def mix(col,b,t):
  return col+(np.asarray(b,dtype='f')-col)*t[:,:,None]
 low=wave(u,v,21,19)
 flow=u+.004*wave(u,v,34,31)+.003*low+.039*np.sin((u-.5)*tau)*np.sin((v-.5)*5.5)
 grain=wave(flow,v,n//3,46);fine=wave(flow,v,n//2,76)
 q=v+.005*low+.0023*grain
 s=a+.019*low+.013*grain
 # Chartreuse breast, greener belly and subtle cool blue wash on back.
 c=mix(np.array([75,125,48],'f'),[181,206,66],step(np.cos(a)*.674+.43)*step((q-.042)*3.85))
 c=mix(c,[94,159,41],step((.43-q)*5.6)*step(2.9-s))
 c=mix(c,[52,126,42],step((.52-q)*5.1)*step((s-1.2)*1.8))
 c=mix(c,[27,176,181],step((.315-q)*11)*step((s-1.27)*2.7))
 c=mix(c,[20,150,226],step((.278-q)*13)*step((s-1.53)*3.39))
 c=mix(c,[117,160,47],step((q-.665)*7.2))
 # Rosy throat arcs above the breast and fades through a muted cheek behind the eye.
 low_edge=.416+.078*s*s
 high_edge=.863-.074*s*s
 boundary=step((q-low_edge+.099)*8.2)*step((high_edge+.046-q)*10.8)*step((2.13-s)*2)
 c=mix(c,[172,174,121],boundary)
 c=mix(c,[253,155,121],step((q-low_edge+.027)*9.2)*step((high_edge+.027-q)*15.5)*step((1.97-s)*2.2))
 c=mix(c,[250,134,90],step((q-.476)*9.5)*step((high_edge+.015-q)*15.5)*step((1.52-s)*2.2))
 # The scarlet front is a crescent above the bill, tapering just behind the eye.
 cap=step((q-.701-.024*s+.004*low)*26)*step((.857-.059*s*s-q+.008*grain)*48)
 c=mix(c,[239,52,31],cap)
 c=mix(c,[238,95,60],.4*step((q-.634)*16.8)*step((.793-q)*17.7)*step((1.47-s)*4))
 tr=q*29;phase=flow*37+np.floor(tr)*.5
 edge=tr%1-.53*(2*np.abs(phase%1-.5))**2
 marking=7*(np.exp(-(edge+.043)**2*96)-np.exp(-(edge-.093)**2*34))
 b=(5.1*grain+4.6*fine+3.9*low+marking*.6+2.5*rng.normal(size=u.shape))
 b+=flecks(u,v,flow)*(1-step((v-.45)*6.4))*.74
 return c+(b*(1-.262*boundary))[:,:,None]
size=.655
neck_lo,neck_hi,neck_factor,neck_z=.496,.766,.258,.225
body=Group('Body',(0,.405,-.033))
neck=Group('Neck',(0,.613,.152),body)
head=Group('Head',(0,.813,.245),neck)
rings=[
 (.119,-.488,.122,-.492,.002),(.128,-.328,.241,-.463,.083),
 (.12,-.185,.334,-.4,.145),(.138,-.046,.406,-.322,.193),
 (.175,.092,.488,-.246,.221),(.242,.217,.554,-.166,.234),
 (.327,.297,.607,-.098,.229),(.418,.358,.644,-.041,.218),
 (.501,.39,.685,-.008,.207),(.574,.401,.723,.02,.192),
 (.638,.431,.771,.044,.185),(.687,.48,.825,.065,.196),
 (.736,.507,.876,.087,.206),(.795,.515,.928,.111,.204),
 (.867,.519,.97,.142,.184),(.92,.484,.993,.179,.158),
 (.959,.418,1.01,.202,.125),(.992,.366,1.017,.24,.08),
 (1.011,.329,1.019,.275,.037),(1.017,.303,1.019,.3,.001)]
rim=[r[:4] for r in rings];widths=[(r[4],0) for r in rings]
mantle(mat('Rose_and_grass',.82,tex('Peach_flow',peach()),False))
Group('LegP',(.1,.267,-.025),body)

