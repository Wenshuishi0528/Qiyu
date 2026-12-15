using Qiyu.Core;
using static System.Math;
internal static partial class FieldChecks
{
    private static void Melody(string folder)
    {
        var rng=new Random(3181);
        int complete=0,improved=0,social=0;
        double start=0,finish=0,freeBefore=0,freeAfter=0;int scored=0,better=0;
        for(int i=0;i<40;i++)
        {
            var f=Flock.Adopt((Species)(i%2),LifeStage.Adult,(ulong)(55200+i));
            f.SongLearning=true;
            var notes=Enumerable.Range(0,4+i%4).Select(_=>new Syllable(800+970*rng.NextDouble(),.136+.18*rng.NextDouble(),.077+.065*rng.NextDouble(),rng.NextDouble()*2-1)).ToArray();
            var pcm=Phonation.Guide(notes);
            if(i==0)
            {
                string file=Path.Combine(folder,"teacher.wav");
                WriteWave(file,pcm);pcm=WhistleFile.Decode(File.ReadAllBytes(file));
                Need(WhistleFile.Decode([1,2,3]).Length==0,"invalid WAV");
            }
            var off=f.Fork(false);
            off.Teach(pcm);off.Advance(2.9);
            Need(off.First.S.Songs.Phrases.Count==0,"frozen observer");
            f.Teach(pcm); f.Advance(.13);
            Need(f.First.S.Songs.Latest==null,"early exposure");
            f=Flock.Load(f.Save());f.Advance(2.8);
            Need(f.First.S.Songs.Latest?.Heard.Length==notes.Length,"listen to full melody "+i);
            var a=f.First.S.Songs.Latest!;
            var held=f.Fork(false);
            var control=held.First.S.Songs.Latest!;
            int originalComparisons=a.Compared,originalPractices=a.Practices;
            var heard=a.Heard.ToArray();
            double Score(Syllable[] tones)
            {
                Need(tones.Length>0,"lost feedback");
                return tones.Select((t,j)=>Abs(1200*Log2(t.Hz/heard[heard.Length-tones.Length+j].Hz))).Average();
            }
            // Same motor apparatus, unseen notes, independent take seeds, real feedback extraction.
            double before=Score(Phonation.Hear(Phonation.Perform(a.Gesture,f.First.S.Species,f.First.S.Seed,91,.92)));
            for(int j=0;j<16;j++)
            {
                var n=a.Gesture[^a.Span..];
                var attempt=new VoiceTake(f.First.S.Seed,f.First.S.Species,(ulong)(i*500+j),false,false,.92,n);
                var feedback=Phonation.Hear(attempt.Dry);
                a.Update(attempt,feedback,f.First.S);
                control.Update(attempt,feedback,held.First.S);
            }
            double after=Score(Phonation.Hear(Phonation.Perform(a.Gesture,f.First.S.Species,f.First.S.Seed,91,.92)));
            double unchanged=Score(Phonation.Hear(Phonation.Perform(control.Gesture,held.First.S.Species,held.First.S.Seed,91,.92)));
            Need(Abs(unchanged-before)<.0001&&control.Compared==originalComparisons&&control.Practices==originalPractices,$"matched frozen control {i}: {originalPractices} / {control.Practices}, {unchanged} vs {before}");
            start+=before;finish+=after;
            if(after<before)improved++;
            Need(a.Span==notes.Length,"incomplete gesture");
            // Next replay uses free-running birds, without invoking the calibrator or forcing a call.
            var natural=Flock.Adopt((Species)(i%2),LifeStage.Adult,(ulong)(55200+i));
            natural.SongLearning=true;
            natural.Teach(pcm);
            natural.Advance(110);
            natural=Flock.Load(natural.Save());
            Need(natural.Join((ulong)(77400+i)),"join");
            natural.Advance(490);
            var learnt=natural.First.S.Songs.Phrases.First(x=>x.Id==1);
            if(learnt.Compared>=3)complete++;
            // Score matched suffixes against the actual teacher, independent of the student's memory.
            if(learnt.First!=null&&learnt.Latest!=null)
            {
                var first=Phonation.Hear(learnt.First.Dry);var last=Phonation.Hear(learnt.Latest.Dry);
                int n=first.Length;
                if(n>=2&&first.Length==learnt.First.Notes.Length&&last.Length==learnt.Latest.Notes.Length&&last.Length>=n&&n<=notes.Length)
                {
                    double Error(Syllable[] source)=>Enumerable.Range(1,n).Average(k=>Abs(1200*Log2(source[^k].Hz/notes[^k].Hz)));
                    double early=Error(first),late=Error(last);
                    freeBefore+=early;freeAfter+=late;scored++;if(early>late)better++;
                }
            }
            if(natural.Second!.S.Songs.Phrases.Any(p=>p.Peers>0&&p.Preset<0))social++;
            if(i==0)
            {
                Console.WriteLine($"autonomous performance: attempts {learnt.Practices}, measured {learnt.Compared}, heard {learnt.Heard.Length}, latest {learnt.Latest?.Notes.Length}, pitch error {learnt.PitchError:F1}");
                if(learnt.First!=null){WriteWave(Path.Combine(folder,"first.wav"),learnt.First.Dry);WriteWave(Path.Combine(folder,"later.wav"),learnt.Latest!.Dry);}
            }
            Need(Flock.Load(natural.Save()).Save()==natural.Save(),"unstable song memory");
        }
        Console.WriteLine($"new melodies: {improved}/40 improved, initial {start/40:F1} cents, 16 corrections {finish/40:F1} cents; spontaneous >=3 measured attempts in 10min {complete}/40; peer exposure {social}/40");
        Console.WriteLine($"matched frozen control unchanged 40/40; autonomous matched suffix (teacher target, 10 min) {better}/{scored} improved, {freeBefore/Max(1,scored):F1} to {freeAfter/Max(1,scored):F1} cents");
        Need(scored>=20&&freeAfter<freeBefore,"autonomous progress");
        Need(improved>=36&&finish<start*.35&&complete>16&&social>4,"feedback/initiative");
    }
}
