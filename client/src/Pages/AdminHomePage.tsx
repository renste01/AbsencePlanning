import { PageShell } from "@/Components/PageShell.tsx";
import { TileGrid } from "@/Components/TileGrid.tsx";
import { UsersIcon } from "@/Components/Icons.tsx";

export function AdminHomePage() {
    return (
        <PageShell
            title="Overblik"
            subtitle="Administration"
            intro="Fra overblikket kan du nemt navigere mellem de forskellige funktioner."
        >
            <TileGrid
                tiles={[
                    {
                        to: "/admin/brugere",
                        title: "Brugeradministration",
                        sub: "Opret brugere og skift adgangskoder",
                        icon: <UsersIcon size={52} stroke={0.9} />,
                        accent: true,
                    },
                ]}
            />
        </PageShell>
    );
}

export default AdminHomePage;