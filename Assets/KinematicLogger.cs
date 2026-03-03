using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using System.IO;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class KinematicLogger : MonoBehaviour
{
    [Header("Data Labeling")]
    [Tooltip("Set this BEFORE pressing play. E.g., 0 for empty hand, 0.5 for 500g, 1.0 for 1kg")]
    public string weightLabel = "0";

    [Header("XR Input Actions")]
    public InputActionProperty velocityAction;
    public InputActionProperty angularVelocityAction;

    [Header("Interaction Setup")]
    [Tooltip("Drag the XR Grab Interactable (your instantaneous cylinder) here.")]
    public XRGrabInteractable targetInteractable;

    private string filePath;
    private StreamWriter writer;
    private bool isRecording = false;
    private Vector3 previousVelocity;

    void Start()
    {
        // Creates a file named like: TelemetryData_1.0kg_20260303_143000.csv
        string fileName = $"TelemetryData_{weightLabel}kg_{System.DateTime.Now:yyyyMMdd_HHmmss}.csv";
        filePath = Path.Combine(Application.dataPath, fileName);

        if (targetInteractable != null)
        {
            targetInteractable.selectEntered.AddListener(StartRecording);
            targetInteractable.selectExited.AddListener(StopRecording);
        }
        else
        {
            Debug.LogError("KinematicLogger: Target Interactable is missing!");
        }
    }

    private void StartRecording(SelectEnterEventArgs args)
    {
        writer = new StreamWriter(filePath, true);

        FileInfo fileInfo = new FileInfo(filePath);
        if (fileInfo.Length == 0)
        {
            // NEW: Added 'power' to the header right before 'weight_label'
            writer.WriteLine("timestamp,pos_x,pos_y,pos_z,rot_x,rot_y,rot_z,rot_w,vel_x,vel_y,vel_z,acc_x,acc_y,acc_z,ang_vel_x,ang_vel_y,ang_vel_z,power,weight_label");
        }

        previousVelocity = velocityAction.action.ReadValue<Vector3>();
        isRecording = true;
        Debug.Log($"Started recording telemetry to {filePath}");
    }

    private void StopRecording(SelectExitEventArgs args)
    {
        isRecording = false;
        if (writer != null)
        {
            writer.Flush();
            writer.Close();
        }
        Debug.Log("Stopped recording telemetry.");
    }

    void FixedUpdate()
    {
        if (!isRecording || writer == null) return;

        float time = Time.time;
        Vector3 pos = transform.position;
        Quaternion rot = transform.rotation;

        Vector3 vel = velocityAction.action.ReadValue<Vector3>();
        Vector3 angVel = angularVelocityAction.action.ReadValue<Vector3>();

        // Calculate Linear Acceleration
        Vector3 acc = (vel - previousVelocity) / Time.fixedDeltaTime;
        previousVelocity = vel;

        // NEW: Calculate Mechanical Power Proxy
        // P = a_x*v_x + (a_y + 9.81)*v_y + a_z*v_z
        float power = (acc.x * vel.x) + ((acc.y + 9.81f) * vel.y) + (acc.z * vel.z);

        // Construct the row. Notice {power:F4} added at the end.
        string row = $"{time:F4},{pos.x:F4},{pos.y:F4},{pos.z:F4},{rot.x:F4},{rot.y:F4},{rot.z:F4},{rot.w:F4},{vel.x:F4},{vel.y:F4},{vel.z:F4},{acc.x:F4},{acc.y:F4},{acc.z:F4},{angVel.x:F4},{angVel.y:F4},{angVel.z:F4},{power:F4},{weightLabel}";

        writer.WriteLine(row);
    }

    void OnDestroy()
    {
        if (writer != null) writer.Close();
        if (targetInteractable != null)
        {
            targetInteractable.selectEntered.RemoveListener(StartRecording);
            targetInteractable.selectExited.RemoveListener(StopRecording);
        }
    }
}