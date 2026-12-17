# Tobi's voice (Phase 2b): cleanup, leveling, shared pitch and timbre, variants, purr loop.
# Usage: python3 voice.py <raw folder> <output folder>
#   raw folder:    app/content/sounds/raw (the untouched originals)
#   output folder: app/content/sounds
# Needs: pip install numpy scipy librosa pyloudnorm soundfile
import sys,json,numpy as np,soundfile as sf,librosa,pyloudnorm as pyln
from scipy import signal
SRC=sys.argv[1] if len(sys.argv)>1 else 'raw'; OUT=sys.argv[2] if len(sys.argv)>2 else '.'; SR=48000
MEOWS=['answer','call','chirp','little','meow','soft']
TARGET=-19.0; PURR_TARGET=-22.0; PEAK=-1.5
K=pyln.Meter(SR)
def active_loudness(y):
    # K-weighted mean square over the active part (frames within 30 dB of the loudest)
    z=y.copy()
    for flt in K._filters.values():
        z=signal.lfilter(flt.b,flt.a,z)
    fr=librosa.util.frame(np.pad(z,(0,1024)),frame_length=1024,hop_length=256)
    ms=np.mean(fr**2,axis=0)+1e-12; db=10*np.log10(ms)
    act=ms[db>db.max()-30]
    return -0.691+10*np.log10(np.mean(act))
def load(n):
    y,sr=sf.read(f'{SRC}/{n}.wav'); return librosa.resample(y,orig_sr=sr,target_sr=SR,res_type='soxr_vhq')
def trim(y,pre=0.012,post=0.05,rel=45):
    rms=librosa.feature.rms(y=y,frame_length=512,hop_length=64)[0]; db=20*np.log10(rms+1e-9)
    idx=np.where(db>db.max()-rel)[0]
    a=max(0,idx[0]*64-int(pre*SR)); b=min(len(y),idx[-1]*64+512+int(post*SR)); return y[a:b]
def fades(y,fi=0.006,fo=0.03):
    a=int(fi*SR); b=int(fo*SR); y=y.copy()
    y[:a]*=np.sin(np.linspace(0,np.pi/2,a))**2; y[-b:]*=np.cos(np.linspace(0,np.pi/2,b))**2; return y
def hp(y,fc=45): 
    sos=signal.butter(2,fc,'hp',fs=SR,output='sos'); return signal.sosfiltfilt(sos,y)
def declick(y):
    d=np.diff(y); s=np.median(np.abs(d))*1.4826+1e-9; bad=np.where(np.abs(d)>14*s)[0]
    # only isolated spikes count as clicks (voiced audio has smooth derivative clusters)
    clicks=[i for i in bad if np.abs(y[i+1]-(y[i]+y[min(i+2,len(y)-1)])/2)>10*s and abs(d[min(i+1,len(d)-1)])>10*s]
    for i in clicks: y[i+1]=(y[i]+y[min(i+2,len(y)-1)])/2
    return y,len(clicks)
def resample_pitch(y,f):   # pitch up by f (length shrinks by f)
    return librosa.resample(y,orig_sr=SR*f,target_sr=SR,res_type='soxr_vhq') if abs(f-1)>1e-4 else y.copy()
def median_f0(y):
    f0,_,_=librosa.pyin(y,fmin=300,fmax=1500,sr=SR,frame_length=2048); return float(np.nanmedian(f0))
def ltas(y):
    f,p=signal.welch(y,SR,nperseg=2048); return f,10*np.log10(p+1e-14)
def level(y,target,offset=0.0):
    g=target+offset-active_loudness(y); y=y*10**(g/20)
    pk=20*np.log10(np.max(np.abs(y))); 
    if pk>PEAK: y=y*10**((PEAK-pk)/20)
    return y
report={}
# ---- meows
clean={}
for n in MEOWS:
    y=hp(load(n)); c=detect=declick(y.copy())[1]; y=fades(trim(y)); clean[n]=y; report[n]={'spikes_seen':c}
# shared pitch: halfway toward 610 Hz, capped at +-5%
for n in MEOWS:
    m=median_f0(clean[n]); f=float(np.clip((610/m)**0.5,0.95,1.05)); clean[n]=fades(resample_pitch(clean[n],f),0.004,0.02)
    report[n].update(f0_before=round(m),pitch_factor=round(f,3))
# shared timbre: each meow moves halfway toward the group's average spectrum, capped at +-4 dB
spec={n:ltas(clean[n]) for n in MEOWS}; fq=spec[MEOWS[0]][0]
sm=lambda v: signal.savgol_filter(v,31,2)
mean=np.mean([sm(spec[n][1]) for n in MEOWS],axis=0)
for n in MEOWS:
    corr=np.clip((mean-sm(spec[n][1]))*0.5,-4,4); corr[fq<200]=0; corr[fq>11000]=np.minimum(corr[fq>11000],0)
    corr-=np.average(corr,weights=10**(mean/10))  # keep overall level, change only the shape
    corr=np.clip(corr,-4,4)
    taps=signal.firwin2(1023,fq/(SR/2),10**(corr/20)); y=signal.fftconvolve(clean[n],taps,'same')
    clean[n]=fades(y,0.004,0.02); report[n]['eq_max_db']=round(float(np.max(np.abs(corr))),1)
# variants
VAR=[(1.0,0.0),(0.962,-0.7),(1.034,0.4),(1.055,-0.4)]
files={}
for n in MEOWS:
    files[n]=[]
    for i,(f,off) in enumerate(VAR):
        y=level(fades(resample_pitch(clean[n],f),0.004,0.02),TARGET,off)
        name=f'{n}_{i+1}.wav'; sf.write(f'{OUT}/{name}',y.astype(np.float32),SR,subtype='PCM_16'); files[n].append(name)
# ---- trill (happy greeting while petted): cleaned, 3 variants
y=hp(load('trill'),60); c=declick(y.copy())[1]; y=fades(trim(y,rel=45),0.006,0.06); report['trill']={'spikes_seen':c}
files['trill']=[]
for i,(f,off) in enumerate([(1.0,0),(0.965,-0.6),(1.04,0.3)]):
    v=level(fades(resample_pitch(y,f),0.004,0.04),-20.0,off); name=f'trill_{i+1}.wav'
    sf.write(f'{OUT}/{name}',v.astype(np.float32),SR,subtype='PCM_16'); files['trill'].append(name)
# ---- purr: seamless loop built from the original and two slightly shifted copies
p=hp(load('purr'),40); c=declick(p.copy())[1]; report['purr']={'spikes_seen':c}
body=p[int(0.03*SR):int(1.31*SR)]
chunks=[body,resample_pitch(body,0.975)[::1],resample_pitch(body,1.02)]
xf=int(0.12*SR); w=np.linspace(0,np.pi/2,xf); fi,fo=np.sin(w),np.cos(w)
out=chunks[0].copy()
for ch in chunks[1:]:
    out=np.concatenate([out[:-xf],out[-xf:]*fo+ch[:xf]*fi,ch[xf:]])
loop=out[xf:].copy(); loop[-xf:]=out[-xf:]*fo+out[:xf]*fi
loop=level(loop,PURR_TARGET)
sf.write(f'{OUT}/purr_loop.wav',loop.astype(np.float32),SR,subtype='PCM_16'); files['purr']=['purr_loop.wav']
# seam check: jump at wrap vs typical sample step
seam=abs(loop[0]-loop[-1]); typ=np.median(np.abs(np.diff(loop)))
report['purr'].update(loop_s=round(len(loop)/SR,3),seam_jump=round(float(seam/typ),2))
json.dump({'files':files,'report':report},open('voice-report.json','w'),indent=1)
print(json.dumps(report,indent=0))
