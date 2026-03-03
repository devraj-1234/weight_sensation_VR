using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using System.IO;

public class KinematicLogger : MonoBehaviour
{
    [Header("Data Labeling")]
    [Tooltip("Set this BEFORE pressing play. E.g., 0 for empty hand, 0.5 for 500g, 1.0 for 1kg")]
    public string weightLabel = "0"; 

    [Header("Interaction Setup")]
    [Tooltip("Drag the XR Grab Interactable (your instantaneous cylinder) here.")]
    public UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable targetInteractable;

    private string filePath;
    private StreamWriter writer;
    private bool isRecording = false;
    
    // Physics tracking variables
    private Vector3 previousPosition;
    private Vector3 previousVelocity;
    private Quaternion previousRotation;

    void Start()
    {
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
            writer.WriteLine("timestamp,pos_x,pos_y,pos_z,rot_x,rot_y,rot_z,rot_w,vel_x,vel_y,vel_z,acc_x,acc_y,acc_z,ang_vel_x,ang_vel_y,ang_vel_z,power,weight_label");
        }

        // Initialize our baseline math trackers the moment the block is grabbed
        previousPosition = transform.position;
        previousVelocity = Vector3.zero;
        previousRotation = transform.rotation;
        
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
        float dt = Time.fixedDeltaTime;

        // 1 & 2. Current Position and Rotation
        Vector3 pos = transform.position;
        Quaternion rot = transform.rotation;

        // 3. Calculate Linear Velocity: v = (p2 - p1) / dt
        Vector3 vel = (pos - previousPosition) / dt;
        previousPosition = pos;

        // 4. Calculate Linear Acceleration: a = (v2 - v1) / dt
        Vector3 acc = (vel - previousVelocity) / dt;
        previousVelocity = vel;

        // 5. Calculate Angular Velocity (The tricky Quaternion math)
        // Find the relative rotation between this frame and last frame
        Quaternion deltaRot = rot * Quaternion.Inverse(previousRotation);
        previousRotation = rot;

        // Convert that difference into an Angle (how much) and an Axis (which direction)
        deltaRot.ToAngleAxis(out float angle, out Vector3 axis);
        
        // Fix the 360-degree wrap-around issue (if it rotates 359 degrees, it actually rotated -1 degree)
        if (angle > 180f) angle -= 360f;

        Vector3 angVel = Vector3.zero;
        // Avoid division by zero or NaN if the controller hasn't rotated at all
        if (Mathf.Abs(angle) > Mathf.Epsilon)
        {
            // Convert angle from degrees to radians for standard ML physics
            float angleRad = angle * Mathf.Deg2Rad;
            // Angular velocity vector (radians per second)
            angVel = (axis.normalized * angleRad) / dt;
        }

        // 6. Calculate Mechanical Power Proxy: P = a_x*v_x + (a_y + 9.81)*v_y + a_z*v_z
        float power = (acc.x * vel.x) + ((acc.y + 9.81f) * vel.y) + (acc.z * vel.z);

        // Bundle into CSV row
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