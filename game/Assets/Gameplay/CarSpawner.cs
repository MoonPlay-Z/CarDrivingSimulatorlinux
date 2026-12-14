using UnityEngine;
using System.Collections;

namespace ECDS
{
    /// <summary>
    /// Spawnea un coche del garaje con física completa configurada
    /// </summary>
    public class CarSpawner : MonoBehaviour
    {
        // Prefabs de coche por defecto (serán asignados desde el garage)
        public GameObject carPrefab;
        
        // Punto de spawn inicial
        public Transform startPoint;
        
        // Referencia al controlador
        private ArcadeCarController carController;
        
        void Start()
        {
            if (carPrefab != null)
            {
                SpawnCarWithPhysics(carPrefab);
            }
        }
        
        /// <summary>
        /// Spawnea un coche y configura toda la física necesaria
        /// </summary>
        /// <param name="prefab">El prefab del coche a spawnear</param>
        public void SpawnCarWithPhysics(GameObject prefab)
        {
            if (prefab == null) return;
            
            // Instanciar el coche en el punto de spawn
            GameObject carInstance = Instantiate(prefab, startPoint.position, startPoint.rotation);
            carInstance.name = prefab.name;
            
            // Asegurar que tiene tag PlayerCar
            carInstance.tag = "PlayerCar";
            
            // 1. Configurar Rigidbody si falta
            Rigidbody rb = carInstance.GetComponent<Rigidbody>();
            if (rb == null)
            {
                rb = carInstance.AddComponent<Rigidbody>();
                rb.useGravity = false;
                rb.mass = 1500f;
                rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
                rb.centerOfMass = new Vector3(0f, -0.5f, 0f);
                Debug.Log($"[CarSpawner] Added Rigidbody to {carInstance.name}");
            }
            
            // 2. Asegurar WheelColliders (mínimo 4)
            WheelCollider[] wheels = carInstance.GetComponentsInChildren<WheelCollider>();
            int wheelCount = wheels.Length;
            
            // Contar wheels en hijos
            for (int i = 0; i < 4; i++)
            {
                if (i >= wheelCount)
                {
                    // Agregar wheel collider faltante
                    GameObject wheelObj = new GameObject($"Wheel{i+1}");
                    wheelObj.transform.SetParent(carInstance.transform);
                    
                    WheelCollider wc = wheelObj.AddComponent<WheelCollider>();
                    wc.radius = 0.35f;
                    wc.mass = 25f;
                    
                    // Suspensión
                    wc.suspensionSpring = new SpringConfig { spring = 15000f, damping = 1000f };
                    wc.forwardFriction = new WheelFrictionCurve { stiffness = 10000f, slope = 0.6f };
                    wc.sidewaysFriction = new WheelFrictionCurve { stiffness = 10000f, slope = 0.6f };
                    
                    // Posición de la rueda
                    float xPos = (i < 2) ? -1.2f : 1.2f;
                    float zPos = (i < 2) ? -1.5f : 1.5f;
                    wc.transform.localPosition = new Vector3(xPos, 0.8f, zPos);
                    
                    // Configurar visual de rueda si existe
                    Transform visual = wc.transform.Find("WheelVisual");
                    if (visual != null)
                    {
                        visual.localPosition = wc.transform.localPosition;
                        visual.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    }
                    
                    wheels = carInstance.GetComponentsInChildren<WheelCollider>();
                }
            }
            
            // 3. Configurar ArcadeCarController
            carController = carInstance.GetComponent<ArcadeCarController>();
            if (carController != null)
            {
                // Asignar todos los wheel colliders
                WheelCollider[] allWheels = carInstance.GetComponentsInChildren<WheelCollider>();
                carController.wheelColliders = allWheels;
                
                // Configurar parámetros por defecto si no están establecidos
                if (carController.maxEngineRPM == 0f)
                    carController.maxEngineRPM = 6500f;
                    
                if (carController.idleRPM == 0f)
                    carController.idleRPM = 800f;
                    
                if (carController.motorTorque == 0f)
                    carController.motorTorque = 400f;
                    
                Debug.Log($"[CarSpawner] Configured ArcadeCarController for {carInstance.name}");
            }
            else
            {
                Debug.LogWarning($"[CarSpawner] No ArcadeCarController found on {carInstance.name}, adding one");
                carController = carInstance.AddComponent<ArcadeCarController>();
                WheelCollider[] allWheels = carInstance.GetComponentsInChildren<WheelCollider>();
                carController.wheelColliders = allWheels;
                carController.maxEngineRPM = 6500f;
                carController.idleRPM = 800f;
                carController.motorTorque = 400f;
            }
            
            // 4. Añadir el inicializador de física
            CarPhysicsInitializer initializer = carInstance.AddComponent<CarPhysicsInitializer>();
            if (carController != null)
                initializer.carController = carController;
            
            Debug.Log($"[CarSpawner] Car spawned and physics initialized: {carInstance.name}");
        }
    }
}
