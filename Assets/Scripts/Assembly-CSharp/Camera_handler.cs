using Cinemachine;
using UnityEngine;

public class Camera_handler : MonoBehaviour
{
	[SerializeField]
	private CinemachineVirtualCamera Follow_camera;

	[SerializeField]
	private CinemachineVirtualCamera Junction_camera;

	[SerializeField]
	private CinemachineVirtualCamera Face_camera;

	[SerializeField]
	private CinemachineFreeLook FreeLook_camera;

	public void Initialize(CinemachineVirtualCamera follow_camera, CinemachineVirtualCamera junction_camera, CinemachineVirtualCamera face_camera, CinemachineFreeLook freeLook_camera)
	{
		Follow_camera = follow_camera;
		Junction_camera = junction_camera;
		Face_camera = face_camera;
		FreeLook_camera = freeLook_camera;
	}

	private void Start()
	{
		Disactivate_Cameras();
	}

	public void Set_Track(CinemachineSmoothPath Track)
	{
		CinemachineTrackedDolly cinemachineComponent = Follow_camera.GetCinemachineComponent<CinemachineTrackedDolly>();
		if (cinemachineComponent != null)
		{
			cinemachineComponent.m_Path = Track;
		}
		else
		{
			Debug.LogError("CinemachineTrackedDolly component not found!");
		}
	}

	public void Set_Follow_Camera()
	{
		Junction_camera.Priority = 0;
		Follow_camera.Priority = 1;
		Face_camera.Priority = 0;
		FreeLook_camera.Priority = 0;
	}

	public void Set_Junction_Camera()
	{
		Junction_camera.Priority = 1;
		Follow_camera.Priority = 0;
		Face_camera.Priority = 0;
		FreeLook_camera.Priority = 0;
	}

	public void Set_Face_Camera()
	{
		Junction_camera.Priority = 0;
		Follow_camera.Priority = 0;
		Face_camera.Priority = 1;
		FreeLook_camera.Priority = 0;
	}

	public void Set_FreeLook_Camera()
	{
		Junction_camera.Priority = 0;
		Follow_camera.Priority = 0;
		Face_camera.Priority = 0;
		FreeLook_camera.Priority = 1;
	}

	public void Switch_FreeLook_Camera()
	{
		if (FreeLook_camera.Priority == 0)
		{
			FreeLook_camera.Priority = 1;
		}
		else
		{
			FreeLook_camera.Priority = 0;
		}
	}

	public void Disactivate_Cameras()
	{
		Junction_camera.Priority = 0;
		Follow_camera.Priority = 0;
		Face_camera.Priority = 0;
		FreeLook_camera.Priority = 0;
	}
}
