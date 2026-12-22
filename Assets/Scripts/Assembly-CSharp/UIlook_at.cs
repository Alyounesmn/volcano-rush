using UnityEngine;

public class UIlook_at : MonoBehaviour
{
	private GameObject _object;

	private void Start()
	{
		_object = GameObject.FindWithTag("MainCamera");
	}

	private void Update()
	{
		if (_object == null)
		{
			return;
		}
		Vector3 forward = base.transform.position - _object.transform.position;
		if (forward.sqrMagnitude > 1E-06f)
		{
			base.transform.rotation = Quaternion.LookRotation(forward);
		}
	}
}
