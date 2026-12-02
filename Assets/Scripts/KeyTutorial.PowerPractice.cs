using System;
using UnityEngine;
using UnityEngine.InputSystem;

public partial class KeyTutorial
{
    readonly Transform[] practiceLegs = new Transform[4];
    readonly float[] practiceBaseLengths = new float[4];
    static Key PowerKey(string power) => power=="giraffe"?Key.Digit2:power=="tennis"?Key.Digit3:power=="ice"?Key.Digit4:Key.Digit5;
    bool PowerOn(string power) => power=="giraffe"?giraffe!=null&&giraffe.active:power=="tennis"?tennis!=null&&tennis.active:power=="ice"?ice!=null&&ice.active:squid!=null&&squid.LookOn;
    bool PracticeEnabled(string power) => power=="giraffe"?showGiraffe:power=="tennis"?showTennis:power=="ice"?showIce:showSquid;
    bool OwnAnyLeg() { for(int i=0;i<4;i++)if(legMine[i])return true;return false; }
    LegInput PracticeInput(int leg) => ti!=null?ti.Get((LegControlSet)leg):default;
    float PracticeLength(int leg) => practiceLegs[leg]!=null?practiceLegs[leg].localScale.y:0f;
    bool EarlierPracticeDone(Lesson current)
    {
        foreach(var l in lessons)
        {
            if(l==current)break;
            if(l.power!=current.power || l.finished || (l.ownerLeg>=0&&!legMine[l.ownerLeg]))continue;
            return false;
        }
        return true;
    }
    /// <summary>★2026-11-25 능력 안내 = 키만 보여 준다(글 없음). 써 보면 바로 다음으로, 안 써도 powerLessonSeconds 뒤엔 넘어간다.
    /// 힘이 꺼져 있으면 그 힘의 숫자 키만 보여 준다(DrawKeyBubble). 예전의 '직접 켜고 꺼 보자' 연습은 없앴다.</summary>
    Lesson Practice(string id,string power,int leg,Key[] keys,Func<int,bool> held,Func<int,bool> effect,Action<int> begin,params float[] durations)
    {
        Lesson l=null;
        l=AddLesson(id,()=>PracticeEnabled(power)&&Got(power)&&legsCaptured&&OwnAnyLeg()
            &&(leg<0||legMine[leg])&&EarlierPracticeDone(l),null,null,null);
        l.power=power;l.ownerLeg=leg;l.practice=new PowerPracticeProgress(durations);l.held=held;l.effect=effect;l.beginAction=begin;
        l.expire=powerLessonSeconds;
        l.onStart=()=>begin?.Invoke(0);
        l.fill=()=>
        {
            for(int n=0;n<keys.Length;n++)
            {
                Add(keys[n],id,leg>=0?LegPalette.BySlot[leg]:Color.white,leg>=0);
                foreach(var c in caps)if(c.group==id&&c.key==keys[n])c.practiceAction=keys.Length==durations.Length?n:-1;
            }
        };
        return l;
    }
    void BuildPowerLessons()
    {
        for(int i=0;i<4;i++){practiceLegs[i]=LegLayout.Find(transform.root,i);practiceBaseLengths[i]=PracticeLength(i);}
        // 기린: + / − (네 다리 한 번에)만
        var initialLengths=new float[4];
        Practice("stretchAll","giraffe",-1,new[]{Key.Equals,Key.Minus},n=>giraffe!=null&&(n==0?giraffe.AllLongerHeld:giraffe.AllShorterHeld),n=>
        {
            if(!PowerOn("giraffe"))return false;
            for(int i=0;i<4;i++)if(n==0?PracticeLength(i)<initialLengths[i]+.06f&&PracticeLength(i)<practiceBaseLengths[i]*giraffe.maxMultiplier-.015f:PracticeLength(i)>initialLengths[i]-.06f&&PracticeLength(i)>practiceBaseLengths[i]+.015f)return false;
            return true;
        },
        _=>{for(int i=0;i<4;i++)initialLengths[i]=PracticeLength(i);},.18f,.18f);

        // 테니스공: 다리마다 붙이기·떼기
        for(int slot=0;slot<4;slot++)
        {
            int i=slot;
            Practice("tennisPractice"+i,"tennis",i,new[]{GrabKeys[i],ReleaseKeys[i]},n=>n==0?PracticeInput(i).grab:PracticeInput(i).release,
                n=>PowerOn("tennis")&&tennis.PracticeStuck((LegControlSet)i)==(n==0),null,0f,0f);
        }
        // 눈사람: 방향키로 미끄러지기
        Vector3 slideStart=Vector3.zero;int slideLeg=0;
        var slide=Practice("iceSlide","ice",-1,new Key[0],_=>
        {var v=PracticeInput(slideLeg);return v.up||v.down||v.left||v.right;},
        _=>PowerOn("ice")&&root!=null&&Vector2.Distance(new Vector2(root.transform.position.x,root.transform.position.z),new Vector2(slideStart.x,slideStart.z))>.15f,
        _=>{slideStart=root!=null?root.transform.position:Vector3.zero;for(int i=0;i<4;i++)if(legMine[i]){slideLeg=i;break;}},.12f);
        // 키 순서 = 위, 왼쪽, 아래, 오른쪽(십자 배치로 그림)
        slide.fill=()=>{var keys=slideLeg==3?new[]{Key.LeftBracket,Key.Semicolon,Key.Quote,Key.Enter}:new[]{Map[slideLeg][0],Map[slideLeg][2],Map[slideLeg][1],Map[slideLeg][3]};foreach(var key in keys)Add(key,slide.id,LegPalette.BySlot[slideLeg],true);};

        // 우주오징어: 다리마다 분사
        for(int slot=0;slot<4;slot++)
        {
            int i=slot;
            var jet=Practice("squidPractice"+i,"squid",i,new[]{Map[i][4]},_=>PracticeInput(i).longer,
                _=>PowerOn("squid")&&squid.PracticeJetting((LegControlSet)i),null,.2f);
            jet.releaseEffect=_=>!squid.PracticeJetting((LegControlSet)i);
        }
    }
}
