using SevenDays.Core;
using UnityEngine;

namespace SevenDays.Presentation.Repair
{
    // Derived from MachineState, including after Continue and travel. Never writes save flags.
    public sealed class MachineStages : MonoBehaviour
    {
        public GameObject[] damaged, restored;
        public GameObject[] mounts;
        public Transform secondHand;
        public Light coreLight, flash;
        MachineState machine;
        GameStateStack state;
        int last = -1, pending;
        float burst;

        public static int Stage(MachineState data)
        {
            int present = 0, incomplete = 0;
            var tasks = data.Tasks;
            for (int i=0; i<tasks.Count; ++i)
            {
                var t=tasks[i];
                int bit=t.module=="M01"?1:t.module=="M05"?2:t.module=="M02"?4:0;
                if (bit==0 || t.preInstalled) continue;
                present |= bit;
                if (!data.IsCompleted(t.id)) incomplete |= bit;
            }
            return present & ~incomplete;
        }

        /// <summary>Phần sàn sau các bộ phận bị máy quây kín: bản lưu cũ đứng ở đó thì đưa ra mép trước, chỗ cầu thang.</summary>
        public static Vector3 OutOfMachine(Vector3 p)
            => Mathf.Abs(p.x) < 2.75f && p.z > 1.75f && p.z < 7f && p.y > .1f && p.y < 2f ? new Vector3(Mathf.Clamp(p.x,-.9f,.9f),.26f,1.5f) : p;

        void OnEnable() { last = -1; pending = 0; burst = 0; }
        void OnDisable()
        {
            if (machine != null) machine.TaskCompleted -= OnTask;
            machine = null;
            if (flash) flash.enabled = false;
        }

        void OnTask(string id)
        {
            if (!machine.TryGetTask(id,out var task)) return;
            int bit=task.module=="M01"?1:task.module=="M05"?2:task.module=="M02"?4:0;
            pending |= Stage(machine) & bit;
        }

        void Update()
        {
            if (machine==null)
            {
                var services=GameContext.Services;
                if (services==null || !services.TryGet(out machine)) return;
                services.TryGet(out state);
                machine.TaskCompleted += OnTask;
            }
            int mask=Stage(machine);
            if (mask!=last) Show(mask);
            if (state==null || state.Current==GameState.Playing)
            {
                if (pending!=0)
                {
                    int active = pending & mask;
                    pending=0;
                    if (active!=0)
                    {
                        flash.transform.localPosition = (active&4)!=0 ? new Vector3(.1f,1.5f,-.65f) :
                            (active&1)!=0 ? new Vector3(1.4f,1.2f,-1.8f) : new Vector3(-1.4f,1.2f,-1.6f);
                        burst=.85f;
                        flash.enabled=true;
                    }
                }
                if (burst>0f)
                {
                    burst=Mathf.Max(0,burst-Time.deltaTime);
                    flash.intensity=9f*Mathf.Sin(Mathf.PI*burst/.85f);
                    flash.enabled=burst>0f;
                }
                if(mask==7) secondHand.Rotate(0,0,-6f*Time.deltaTime,Space.Self);
            }
        }

        public void Show(int mask)
        {
            for(int i=0;i<4;i++)
            {
                // Khung (đồng hồ lớn, nồi hơi, sàn) thuộc các bộ phận đã sửa sẵn nên luôn dùng hình lành.
                bool repaired=i==3 || (mask & (1<<i))!=0;
                damaged[i].SetActive(!repaired);
                restored[i].SetActive(repaired);
                if(i<3) mounts[i].SetActive(!repaired);
            }
            coreLight.enabled=(mask&4)!=0;
            secondHand.gameObject.SetActive(mask==7);
            last=mask;
        }
    }
}
