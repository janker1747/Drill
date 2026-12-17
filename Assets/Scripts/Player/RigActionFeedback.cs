using System;
using UnityEngine;

// Pixel effects with a world-space source, a moving attachment, or a lifetime tied to gameplay.
internal sealed class RigActionFeedback
{
    private enum Art { Bit, Fan, Chip, Plate, Patch, Heart, Tracks, Nozzle, Cell, Shock, Fire, Lava, Echo, Rune, Socket, Trail, Elastic, Halo }
    private enum Flight { World, Travel, Collect, Attached, Melt }
    private static Sprite[,] frames;
    internal static Sprite StoneHeart => Frame(Art.Heart, 0);
    private static Sprite Frame(Art art, int index)
    {
        if (frames == null)
        {
            frames = new Sprite[Enum.GetValues(typeof(Art)).Length, 6];
            foreach (var sprite in Resources.LoadAll<Sprite>("Effects/RigActions"))
            {
                int split = sprite.name.LastIndexOf('_');
                if (split > 0 && Enum.TryParse(sprite.name.Substring(0, split), out Art key)
                    && int.TryParse(sprite.name.Substring(split + 1), out int n) && (uint)n < 6)
                    frames[(int)key,n] = sprite;
            }
        }
        return frames[(int)art,index];
    }

    private sealed class Puff
    {
        public SpriteRenderer View;
        public Art Art;
        public Flight Motion;
        public Transform Anchor;
        public Vector3 From, Delta;
        public float Age, Life, Width, Angle;
        public Color Tint;
        public Sprite RockSprite;
        public Vector2 RockScale;
        public float Delay;
    }
    private readonly PlayerMovement move;
    private readonly RunItemController items;
    private readonly Transform rig;
    private readonly SpriteRenderer body, drill, left, right, matrix, patch, tether, rune, core, halo;
    private readonly SpriteRenderer[] parts, copies;
    private readonly bool[] originalForceOff;
    private readonly Vector3[] scatter = {new Vector3(-.5f,.35f),new Vector3(.45f,.3f),Vector3.left*.8f,Vector3.right*.8f,Vector3.down*.85f};
    private readonly Puff[] puffs = new Puff[56];
    private int cursor, blueSteps, stoneMask;
    private float rebuild, matrixSettle, patchSettle, heatTime, trailClock;
    private bool blueMoving;
    private Vector3 lastTrail;
    private float Cell => Mathf.Min(move.CellSize.x,move.CellSize.y);

    internal RigActionFeedback(PlayerMovement movement, RunItemController controller)
    {
        move=movement; rig=move.transform; items=controller;
        body=Part("body"); drill=Part("Drill"); left=Part("LeftWheel"); right=Part("RightWheel");
        parts=new[]{body,Part("Face"),left,right,drill};
        copies=new SpriteRenderer[parts.Length];originalForceOff=new bool[parts.Length];
        matrix=View("Matrix stone plates");patch=View("Repaired stone plating");tether=View("Hydraulic tether");
        rune=View("Catalyst socket");core=View("Amulet core");halo=View("Amulet light");
    }
    private SpriteRenderer Part(string name)
    {
        foreach(var r in rig.GetComponentsInChildren<SpriteRenderer>(true))if(r.name==name)return r;
        return null;
    }
    private SpriteRenderer View(string name)
    {
        var child=new GameObject(name,typeof(SpriteRenderer));
        child.transform.SetParent(rig,false);
        var view=child.GetComponent<SpriteRenderer>();view.sortingOrder=10;view.enabled=false;return view;
    }
    private static void Pose(SpriteRenderer v, Vector3 point, float angle, Vector2 worldSize)
    {
        v.transform.SetPositionAndRotation(new Vector3(point.x,point.y,-.35f),Quaternion.Euler(0,0,angle));
        var parent=v.transform.parent.lossyScale;
        v.transform.localScale=new Vector3(worldSize.x/Mathf.Max(.001f,Mathf.Abs(parent.x)),worldSize.y/Mathf.Max(.001f,Mathf.Abs(parent.y)),1);
    }
    private void Stamp(SpriteRenderer view, Art art, Vector3 point, float angle, Vector2 size, int frame=0)
    {
        view.sprite=Frame(art,frame);Pose(view,point,angle,size);view.enabled=true;
    }
    private Puff Emit(Art art, Flight motion, Vector3 source, Vector3 delta, float width, float life,
        Transform anchor=null, float angle=0, Color? tint=null)
    {
        var p=puffs[cursor];
        if(p==null)p=puffs[cursor]=new Puff{View=View("Run action "+cursor)};
        cursor=(cursor+1)%puffs.Length;
        p.Art=art;p.Motion=motion;p.From=source;p.Delta=delta;p.Anchor=anchor??rig;
        p.Age=0;p.Delay=0;p.Life=life;p.Width=width*Cell;p.Angle=angle;p.Tint=tint??Color.white;
        p.View.flipX=p.View.flipY=false;
        p.View.sortingOrder=art==Art.Trail?0:12;
        Draw(p);return p;
    }
    private void Draw(Puff p)
    {
        float t=Mathf.Clamp01(p.Age/p.Life);
        float angle=p.Angle;Vector3 pos=p.From;Vector2 size=Vector2.one*p.Width;
        switch(p.Motion)
        {
            case Flight.Melt:
                float melt=Mathf.Clamp01((p.Age-p.Delay)/(p.Life-p.Delay));
                p.View.sprite=p.RockSprite;
                Pose(p.View,pos+Vector3.down*(Cell*.2f*melt),angle,
                    Vector2.Scale(p.RockScale,new Vector2(1+.08f*melt,1-.75f*melt)));
                Color ember=Color.Lerp(Color.white,new Color(1,.42f,.08f),Mathf.Min(1,melt*3));
                ember.a=1-melt;p.View.color=ember;p.View.enabled=true;return;
            case Flight.Travel:pos+=p.Delta*Mathf.SmoothStep(0,1,t);break;
            case Flight.Collect:pos=Vector3.Lerp(p.From,p.Anchor.position+p.Anchor.rotation*p.Delta,t*t);break;
            case Flight.Attached:
                pos=p.Anchor.position+p.Anchor.rotation*p.Delta;angle+=p.Anchor.eulerAngles.z;
                if(p.Art==Art.Nozzle)pos-=p.Anchor.up*Cell*.15f*Mathf.Sin(t*Mathf.PI);
                break;
        }
        Stamp(p.View,p.Art,pos,angle,size,Mathf.Min(5,(int)(t*6)));
        Color color=p.Tint;color.a*=1-Mathf.InverseLerp(.72f,1,t);p.View.color=color;
    }
    private Vector3 BodyPoint => body!=null?body.bounds.center:rig.position;
    internal void Melt(SpriteRenderer rock,float delay)
    {
        if(!items.Player.IsPlaying||rock.sprite==null)return;
        var p=Emit(Art.Lava,Flight.World,rock.transform.position,Vector3.zero,1,delay+.22f);
        p.Motion=Flight.Melt;p.View.sortingOrder=3;
        p.RockSprite=rock.sprite;p.RockScale=rock.transform.lossyScale;p.Angle=rock.transform.eulerAngles.z;
        p.View.flipX=rock.flipX;p.View.flipY=rock.flipY;p.Delay=delay;
        Draw(p);
    }
    private float RigAngle => rig.eulerAngles.z;
    private void Chips(Vector3 at,bool collect,Transform anchor=null)
    {
        for(int i=0;i<4;i++)
        {
            Vector3 offset=Quaternion.Euler(0,0,32+90*i)*Vector3.up*Cell;
            Emit(Art.Chip,collect?Flight.Collect:Flight.Travel,at+offset*(collect?.22f:.1f),
                offset*(collect?.10f:.55f),.20f,.23f+.025f*i,anchor,i*62);
        }
    }
    internal static bool Custom(int n)
    {
        switch(n)
        {
            case 4:case 6:case 7:case 8:case 9:case 12:case 19:case 20:case 22:case 24:case 26:
            case 28:case 29:case 30:case 32:case 33:case 34:case 35:case 38:case 39:case 40:return true;
            default:return false;
        }
    }
    internal void Activate(int n,Vector3 at,Vector2Int direction)
    {
        Vector2Int dir=direction==Vector2Int.zero?Vector2Int.down:direction;
        Vector3 delta=Vector2.Scale(dir,move.CellSize);
        float angle=Vector2.SignedAngle(Vector2.up,dir);
        switch(n)
        {
            case 6:Emit(Art.Fire,Flight.World,at,Vector3.zero,.73f,.22f);break;
            case 7:Emit(Art.Bit,Flight.Travel,at,delta,.54f,.23f,angle:angle);break;
            case 12:Chips(at,true,body!=null?body.transform:rig);matrixSettle=.22f;break;
            case 20:Gold(left);Gold(right);break;
            case 22:
                Vector2 side=new Vector2(-dir.y,dir.x);
                for(int sign=-1;sign<=1;sign+=2)
                    Emit(Art.Fan,Flight.Travel,at,Vector2.Scale(side*sign,move.CellSize),.52f,.21f,angle:Vector2.SignedAngle(Vector2.up,side*sign));
                break;
            case 26:StartRebuild();break;
            case 28:Chips(at,true,body!=null?body.transform:rig);patchSettle=.2f;break;
            case 29:if(items.Settings(29).duration>0)ShieldWave();break;
            case 30:ShieldWave();blueSteps=2;break;
            case 32:
                for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)
                {
                    Vector2 d=new Vector2(x,y);
                    Emit(Art.Bit,Flight.Travel,at,Vector2.Scale(d,move.CellSize),.42f,.26f,angle:Vector2.SignedAngle(Vector2.up,d));
                }
                break;
            case 33:Emit(Art.Echo,Flight.World,at,Vector3.zero,.8f,.24f);break;
            case 34:heatTime=items.Settings(34).duration;break;
            case 35:
                items.Grid?.PlayLavaSpill(at,dir);
                break;
            case 38:
                var gun=drill!=null?drill.transform:rig;
                Emit(Art.Nozzle,Flight.Attached,at,Vector3.down*Cell*.15f,.65f,.46f,gun,180);
                Chips(at,true,gun);
                Emit(Art.Cell,Flight.Attached,at,Vector3.right*Cell*.18f,.43f,.56f,gun);
                break;
            case 40:
                Emit(Art.Rune,Flight.Travel,rune.enabled?rune.transform.position:BodyPoint,at- (rune.enabled?rune.transform.position:BodyPoint),.38f,.22f);
                Emit(Art.Echo,Flight.World,at,Vector3.zero,.74f,.32f,tint:new Color(.76f,.55f,1));
                break;
        }
    }
    private void ShieldWave()
    {
        // Both shield items may consume the same hit.
        if(lastShieldFrame==Time.frameCount)return;
        lastShieldFrame=Time.frameCount;
        Emit(Art.Shock,Flight.Attached,rig.position,Vector3.zero,1.55f,.29f);
    }
    private int lastShieldFrame=-1;
    private void Gold(SpriteRenderer track)
    {
        if(track==null)return;
        Emit(Art.Tracks,Flight.Attached,track.transform.position,Vector3.zero,
            Mathf.Max(track.bounds.size.x,track.bounds.size.y)/Cell*1.12f,.74f,track.transform);
    }
    internal void DirectImpact()
    {
        if(matrix.enabled||matrixSettle>0){Chips(BodyPoint,false);matrix.enabled=false;matrixSettle=0;}
    }
    private int ReadMarks()
    {
        int mask=0;
        for(int i=0;i<items.Player.CurrentHealth&&i<31;i++)if(items.IsStoneHeart(i))mask|=1<<i;
        return mask;
    }
    internal void HealthChanged(int current,int max)
    {
        if(items==null)return;
        int next=ReadMarks();
        if((stoneMask & ~next)!=0 && current>0)Chips(BodyPoint,false);
        stoneMask=next;
        if(stoneMask==0)patch.enabled=false;
    }
    internal void StepStarted()
    {
        if(move.PredictionDirection==Vector2Int.zero)return;
        blueMoving=blueSteps>0;
        if(blueMoving)blueSteps--;
        lastTrail=rig.position;trailClock=0;
    }
    internal void StepFinished(Vector3 start,Vector3 end,bool drilled)
    {
        if(blueMoving||heatTime>0)Trail((start+end)*.5f);
        blueMoving=false;
    }
    private void Trail(Vector3 pos)
    {
        if(blueMoving)Emit(Art.Trail,Flight.World,pos,Vector3.zero,.65f,.25f,angle:RigAngle,tint:new Color(.26f,.76f,1,.8f));
        if(heatTime>0)Emit(Art.Trail,Flight.World,pos,Vector3.zero,.84f,.28f,angle:RigAngle,tint:new Color(1,.49f,.15f,.68f));
    }
    private void StartRebuild()
    {
        rebuild=RunItemController.ReassemblySeconds;
        for(int i=0;i<parts.Length;i++)
        {
            var part=parts[i];if(part==null||!part.enabled)continue;
            var proxy=copies[i]??(copies[i]=View("Amulet fragment "+part.name));
            proxy.sprite=part.sprite;proxy.color=part.color;proxy.flipX=part.flipX;proxy.flipY=part.flipY;
            proxy.sortingOrder=part.sortingOrder+15;proxy.enabled=true;
            originalForceOff[i]=part.forceRenderingOff;part.forceRenderingOff=true;
        }
        core.sprite=items.Inventory.Find(26)?.Definition.Icon;core.sortingOrder=14;
        DrawRebuild();
    }
    private void DrawRebuild()
    {
        float t=1-rebuild/RunItemController.ReassemblySeconds;
        float spread=Mathf.SmoothStep(0,1,Mathf.Min(1,t/.27f))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.48f,1,t)));
        for(int i=0;i<parts.Length;i++)
        {
            var copy=copies[i];if(copy==null||!copy.enabled)continue;
            var part=parts[i];
            Vector3 pos=part.transform.position+rig.rotation*scatter[i]*(Cell*spread);
            Pose(copy,pos,part.transform.eulerAngles.z+spread*(i%2==0?28:-34),part.transform.lossyScale);
        }
        if(core.sprite!=null)
        {
            float s=Cell*(.3f+.25f*spread)/Mathf.Max(.01f,core.sprite.bounds.size.y);
            Pose(core,BodyPoint,0,Vector2.one*s);core.enabled=true;
        }
        Stamp(halo,Art.Halo,BodyPoint,0,Vector2.one*Cell*(.7f+.25f*spread),Mathf.Min(5,(int)(t*6)));
    }
    private void EndRebuild()
    {
        for(int i=0;i<parts.Length;i++)if(copies[i]!=null&&copies[i].enabled)
        {parts[i].forceRenderingOff=originalForceOff[i];copies[i].enabled=false;}
        core.enabled=halo.enabled=false;rebuild=0;
    }
    internal void Advance(float dt)
    {
        if(items==null||dt<=0)return;
        foreach(var p in puffs)if(p!=null&&p.View.enabled)
        {p.Age+=dt;if(p.Age>=p.Life)p.View.enabled=false;else Draw(p);}
        if(rebuild>0){rebuild-=dt;if(rebuild>0)DrawRebuild();else EndRebuild();}
        if(matrixSettle>0){matrixSettle-=dt;if(matrixSettle<=0)matrix.enabled=true;}
        if(matrix.enabled)Stamp(matrix,Art.Plate,BodyPoint,RigAngle,Vector2.one*Cell*.73f);
        patchSettle=Mathf.Max(0,patchSettle-dt);
        if(stoneMask!=0&&patchSettle==0)Stamp(patch,Art.Patch,BodyPoint,RigAngle,Vector2.one*Cell*.9f);
        if(items.CopyPrepared)Stamp(rune,Art.Socket,BodyPoint+rig.up*Cell*.32f,RigAngle,Vector2.one*Cell*.34f,(int)(Time.time*8)%6);
        else rune.enabled=false;
        if(move.Tethered)
        {
            Vector3 to=move.TetherPoint;Vector3 from=rig.position;
            Stamp(tether,Art.Elastic,(from+to)*.5f,Vector2.SignedAngle(Vector2.up,to-from),new Vector2(Cell*.32f,Vector2.Distance(from,to)));
        }
        else tether.enabled=false;
        if((blueMoving||heatTime>0)&&move.IsMoving)
        {
            trailClock+=dt;
            if(trailClock>=.034f&&Vector2.Distance(lastTrail,rig.position)>Cell*.13f){Trail(rig.position);trailClock=0;lastTrail=rig.position;}
        }
        heatTime=Mathf.Max(0,heatTime-dt);
    }
    internal void Clear()
    {
        EndRebuild();foreach(var p in puffs)if(p!=null)p.View.enabled=false;
        matrix.enabled=patch.enabled=tether.enabled=rune.enabled=false;
        blueSteps=stoneMask=0;blueMoving=false;matrixSettle=patchSettle=heatTime=0;lastShieldFrame=-1;
    }
}
