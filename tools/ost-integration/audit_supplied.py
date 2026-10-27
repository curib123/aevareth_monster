"""Safely retain and inspect the user-supplied OST archive, without Unity."""
from pathlib import Path, PurePosixPath
import hashlib,json,stat,zipfile,shutil,subprocess,re
import numpy as np
import soundfile as sf
import mido

ROOT=Path(__file__).resolve().parents[2]
ZIP=Path('C:/Users/studi/Downloads/Aevareth_OST_Unity_Game_Ready.zip')
OUT=ROOT/'tools/ost-integration'
sha=hashlib.sha256(ZIP.read_bytes()).hexdigest()
LOCAL=ROOT/'AudioProduction/UserOST'/sha
LOCAL.mkdir(parents=True,exist_ok=True)
shutil.copy2(ZIP,LOCAL/ZIP.name)
with zipfile.ZipFile(ZIP) as archive:
    infos=archive.infolist()
    if sum(f.file_size for f in infos)>500_000_000:raise ValueError('archive too large')
    for entry in infos:
        p=PurePosixPath(entry.filename.replace('\\','/'))
        mode=entry.external_attr>>16
        if p.is_absolute() or '..' in p.parts or ':' in str(p) or stat.S_ISLNK(mode):raise ValueError('unsafe ZIP entry '+entry.filename)
        dest=(LOCAL/Path(*p.parts)).resolve()
        if not dest.is_relative_to(LOCAL.resolve()):raise ValueError('ZIP traversal')
        if entry.is_dir():dest.mkdir(parents=True,exist_ok=True);continue
        dest.parent.mkdir(parents=True,exist_ok=True)
        content=archive.read(entry)
        if dest.exists() and dest.read_bytes()!=content:raise ValueError('preserved extraction differs '+entry.filename)
        dest.write_bytes(content)
source=OUT/'supplied';source.mkdir(exist_ok=True)
for midi in (LOCAL/'MIDI_Editable').glob('*.mid'):shutil.copy2(midi,source/midi.name)
shutil.copy2(LOCAL/'TRACKLIST.json',source/'TRACKLIST.json')

report={'archiveSha256':sha,'archiveBytes':ZIP.stat().st_size,'extraction':str(LOCAL.relative_to(ROOT)),'zipEntries':[], 'tracks':[]}
for info in infos:
    p=LOCAL/Path(*PurePosixPath(info.filename).parts)
    report['zipEntries'].append({'path':info.filename,'bytes':info.file_size,'sha256':hashlib.sha256(p.read_bytes()).hexdigest()})
for ogg in sorted((LOCAL/'Unity_OGG').glob('*.ogg')):
    audio,rate=sf.read(ogg,dtype='float32',always_2d=True)
    length=len(audio);win=round(rate*.25);n=length//win
    rms=np.sqrt(np.mean(audio[:n*win].reshape(n,win,audio.shape[1])**2,axis=(1,2)))
    cmd=[shutil.which('ffmpeg'),'-hide_banner','-nostdin','-i',str(ogg),'-af','loudnorm=I=-23:TP=-3:LRA=9:print_format=json','-f','null','-']
    result=subprocess.run(cmd,capture_output=True,text=True,check=True)
    loud=json.loads(re.search(r'\{\s*"input_i".*?\}',result.stderr,re.S).group(0))
    mid=mido.MidiFile(LOCAL/'MIDI_Editable'/(ogg.stem+'.mid'))
    tempos=[];meters=[];programs=[];notes=0;parts=[]
    for track in mid.tracks:
        tick=0;on=[];name=''
        for msg in track:
            tick+=msg.time
            if msg.type=='track_name':name=msg.name
            if msg.type=='set_tempo':tempos.append({'tick':tick,'bpm':mido.tempo2bpm(msg.tempo)})
            if msg.type=='time_signature':meters.append({'tick':tick,'numerator':msg.numerator,'denominator':msg.denominator})
            if msg.type=='program_change':programs.append({'channel':msg.channel,'program':msg.program})
            if msg.type=='note_on' and msg.velocity>0:notes+=1;on.append([tick,msg.note,msg.velocity])
        if on:parts.append({'name':name,'channel':next((m.channel for m in track if not m.is_meta),0),'noteCount':len(on),'firstNotes':on[:16],'lastNoteOnTick':on[-1][0]})
    row={'filename':ogg.name,'sha256':hashlib.sha256(ogg.read_bytes()).hexdigest(),'decodedFrames':length,'sampleRate':rate,'channels':audio.shape[1],'durationSeconds':length/rate,
         'lufsI':float(loud['input_i']),'truePeakDbtp':float(loud['input_tp']),'samplePeak':float(np.max(np.abs(audio))),
         'boundaryJump':float(np.max(np.abs(audio[-1]-audio[0]))),'adjacentJumpP999':float(np.percentile(np.abs(np.diff(audio,axis=0)),99.9)),
         'rmsFirstQuarterSecond':float(rms[0]),'rmsLastQuarterSecond':float(rms[-1]),'rmsMedian':float(np.median(rms)),
         'rmsFirst2Seconds':float(np.sqrt(np.mean(audio[:2*rate]**2))),'rmsLast2Seconds':float(np.sqrt(np.mean(audio[-2*rate:]**2))),
         'silentQuarterSecondWindows':int(np.sum(rms<1e-5)),'quarterSecondRms':rms.tolist(),
         'midiSeconds':mid.length,'midiTicksPerBeat':mid.ticks_per_beat,'tempos':tempos,'meters':meters,'programs':programs,'noteCount':notes,'parts':parts}
    report['tracks'].append(row)
    print(json.dumps({k:row[k] for k in ['filename','durationSeconds','lufsI','truePeakDbtp','boundaryJump','rmsFirst2Seconds','rmsLast2Seconds','silentQuarterSecondWindows','midiSeconds','tempos','meters','programs']}),flush=True)
(OUT/'supplied-audit.json').write_text(json.dumps(report,indent=2)+'\n')
print('Source archive SHA256 '+sha,flush=True)
