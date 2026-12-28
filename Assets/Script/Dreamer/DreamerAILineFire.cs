using BehaviorTree;
using Script.Charactor;
using UnityEngine;
using UnityEngine.Playables;

namespace Script.Dreamer
{
    public class DreamerAILineFire:Node
    {
        /// <summary>攻击线预制体上没有 PlayableDirector 时的兜底存活时长（秒）。</summary>
        private const float FallbackLifeTime = 3f;

        private Transform _transform;
        private float _sanMax = 100;
        private string m_Prefab_Path = "Prefab/Dreamer/Attack/AttackLine";
        private GameObject m_Prefab;
        private float _fireRate = 1f;
        private float timeCounter = 0;
        private float fireTimeCounter = 0;
        
        private float startFireTime = 1f;
        private float duration = 5f;

        private bool isPlay = false;
        
        private PlayableDirector _playableDirector;
        
        public DreamerAILineFire(Transform transform, float sanMax, PlayableDirector playableDirector)
        {
            _sanMax = sanMax;
            _transform = transform;
            _playableDirector = playableDirector;
            m_Prefab = Resources.Load(m_Prefab_Path) as GameObject;
        }
        
        public override NodeState Evaluate()
        {
            fireTimeCounter += Time.deltaTime;
            if ((float)GetData("skillTimeCounter") >= startFireTime && (float)GetData("skillTimeCounter") <= startFireTime + duration
                && fireTimeCounter > _fireRate)
            {
                fireTimeCounter = 0;

                System.Collections.Generic.List<ICharacter> characters = DreamDreamGame.Instance.Initialized
                    ? DreamDreamGame.Instance.GetCharacters()
                    : null;
                // 玩家死亡后列表里会残留已销毁的角色，这里一并挡掉。
                if (m_Prefab == null || characters == null || characters.Count == 0 || characters[0] == null)
                {
                    state = NodeState.RUNNING;
                    return state;
                }

                Vector3 targetPostion = characters[0].transform.position;
                SpawnAttackLine(new Vector3(targetPostion.x, 0, 2));
                SpawnAttackLine(new Vector3(targetPostion.x - 4, 0, 2));
                SpawnAttackLine(new Vector3(targetPostion.x + 4, 0, 2));
            }
            //if ((float)GetData("skillTimeCounter") >= 5)
            //{
            //    isPlay = false;
            //    _playableDirector.Stop();
            //    _playableDirector.initialTime = 0;
            //}
            //else if ((float)GetData("skillTimeCounter") > 3 && !isPlay)
            //{
            //    isPlay = true;
            //    _playableDirector.initialTime = 1;
            //    Debug.Log("palya aaaa!!");
            //    _playableDirector.Play();
            //}
            //if (timeCounter > duration || (float)GetData("skillTimeCounter") < startFireTime || (float)GetData("skillTimeCounter") > startFireTime+duration)
            //{
            //    timeCounter = 0;
            //    state = NodeState.SUCCESS;
            //    return state;
            //}
            //timeCounter += Time.deltaTime;
            //fireTimeCounter += Time.deltaTime;
            //if (fireTimeCounter > _fireRate)
            //{
            //    IBullet bullet = Resources.Load<IBullet>(m_Bullet_Path);
            //    Vector3 newDir;
            //    //Debug.Log(DreamDreamGame.Instance);
            //    for (int i = 0; i < _bulletNum; i++)
            //    {
            //        //tempDir += new Vector3(0, fireAngle / (bulletNum-1) * i - fireAngle / 2, 0);
            //        IBullet newBullet = DreamDreamGame.Instance.CreateBullet(bullet, _transform.position, _transform.rotation,
            //            DreamDreamGame.Instance.GetBulletName(bullet), 
            //            0);
            //        newBullet.transform.Rotate(Vector3.up, _fireAngel / (_bulletNum-1) * i - _fireAngel / 2);
            //        //newBullet.gameObject.GetComponent<Rigidbody>().velocity = tempDir.normalized * bullet.GetSpeed();
            //        newBullet.gameObject.GetComponent<Rigidbody>().velocity = newBullet.transform.forward * bullet.GetSpeed();
            //    }
//
            //    fireTimeCounter = 0;
            //}

            //if (timeCounter > 3)
            //{
            //    parent.parent.SetData("sanCurrent", _sanMax);
            //    DreamDreamGame.Instance.SetSan_UI((float)(GetData("sanCurrent")));
            //    timeCounter = 0;
            //    state = NodeState.FAILURE;
            //    return state;
            //}

            state = NodeState.RUNNING;
            return state;
        }

        /// <summary>
        /// 生成一条攻击线，并在它的 Timeline 播完后自动销毁。
        /// 原来这里只 Instantiate 不回收，攻击线会在场景里无限堆积。
        /// </summary>
        /// <param name="position">生成位置</param>
        private void SpawnAttackLine(Vector3 position)
        {
            // 原来传的是 new Quaternion(0,0,0,0)，全零是非法四元数，这里用单位四元数。
            GameObject line = GameObject.Instantiate(m_Prefab, position, Quaternion.identity);
            DreamDreamGame.Active?.Online?.TrackLine(line);

            PlayableDirector director = line.GetComponent<PlayableDirector>();
            float lifeTime = director != null && director.duration > 0
                ? (float)director.duration
                : FallbackLifeTime;
            GameObject.Destroy(line, lifeTime);
        }
    }
}