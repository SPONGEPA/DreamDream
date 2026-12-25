using UnityEngine;

public class CameraController : MonoBehaviour
{
    public Transform target; // 目标对象（玩家）
    public float smoothSpeed = 0.125f; // 平滑速度
    public Vector3 offset; // 摄像机相对于目标的偏移量

    // 地图边界
    public BoxCollider mapBounds; // 使用BoxCollider定义地图边界
    private Bounds calculatedBounds;
    private Vector2 minPosition;
    private Vector2 maxPosition;

    void Start()
    {
        // 初始化边界
        InitializeBounds();
    }

    private void InitializeBounds()
    {
        if (mapBounds != null)
        {
            // 从BoxCollider获取边界
            calculatedBounds = mapBounds.bounds;
            
            // 获取摄像机的视口边界
            Vector3 viewportBottomLeft = Camera.main.ViewportToWorldPoint(new Vector3(0, 0, offset.magnitude));
            Vector3 viewportTopRight = Camera.main.ViewportToWorldPoint(new Vector3(1, 1, offset.magnitude));
            
            // 确保摄像机的视口边界不超出地图边界
            minPosition.x = calculatedBounds.min.x - (viewportBottomLeft.x - transform.position.x);
            maxPosition.x = calculatedBounds.max.x - (viewportTopRight.x - transform.position.x);

            minPosition.y = calculatedBounds.min.z - (viewportBottomLeft.z - transform.position.z);
            maxPosition.y = calculatedBounds.max.z - (viewportTopRight.z - transform.position.z);
            Debug.Log(minPosition);
            Debug.Log(maxPosition);
        }
    }

    void LateUpdate()
    {
        if (target == null)
            return;

        // 计算目标位置加上偏移量后的理想位置
        Vector3 desiredPosition = target.position + offset;

        // 将理想位置限制在地图边界内
        ClampToBounds(ref desiredPosition);

        // 平滑地向理想位置移动
        transform.position = Vector3.Lerp(transform.position, desiredPosition, smoothSpeed);
    }

    private void ClampToBounds(ref Vector3 position)
    {
        if (calculatedBounds == null)
            return;

        if (position.x > maxPosition.x) position.x = maxPosition.x;
        if (position.z > maxPosition.y) position.z = maxPosition.y;
        if (position.x < minPosition.x) position.x = minPosition.x;
        if (position.z < minPosition.y) position.z = minPosition.y;
    }
}